using System.Net;
using System.Net.Http.Headers;
using MooltyMovie.Server.Players;

namespace MooltyMovie.Tests.Players;

public sealed class PlayersServerTests
{
    private const string Secret = "un-secret";

    private static readonly PlayerMovie[] Movies = [new("Q1", 1700, 30), new("Q2", 1500, 30), new("Q3", 1300, 30)];

    [Fact]
    public async Task Ranking_OrdersTheMoviesOfAllPlayers()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "2"));
        await server.SaveAsync(NewId(), Secret, server.Now, Movies);
        await server.SaveAsync(NewId(), Secret, server.Now, Movies);

        var ranking = await server.ReadRankingAsync();

        Assert.Equal(2, ranking.Players);
        Assert.Equal(["Q1", "Q2", "Q3"], ranking.Movies.Select(movie => movie.Id));
        Assert.All(ranking.Movies, movie => Assert.Equal(2, movie.Players));
        Assert.Equal(0.5, ranking.Movies[1].Score);
    }

    [Fact]
    public async Task Ranking_HidesMoviesWithTooFewPlayers()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "2"));
        await server.SaveAsync(NewId(), Secret, server.Now, Movies);
        await server.SaveAsync(NewId(), Secret, server.Now, new PlayerMovie("Q1", 1700, 40), new PlayerMovie("Q2", 1500, 40));

        var ranking = await server.ReadRankingAsync();

        Assert.Equal(["Q1", "Q2"], ranking.Movies.Select(movie => movie.Id));
    }

    [Fact]
    public async Task Ranking_IgnoresPlayersWithTooFewDuels()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "1"));
        await server.SaveAsync(NewId(), Secret, server.Now, new PlayerMovie("Q1", 1600, 29), new PlayerMovie("Q2", 1400, 29));

        var ranking = await server.ReadRankingAsync();

        Assert.Equal(0, ranking.Players);
        Assert.Empty(ranking.Movies);
    }

    [Fact]
    public async Task Save_Again_ReplacesTheScores()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "1"));
        var id = NewId();
        await server.SaveAsync(id, Secret, server.Now, Movies);
        await server.SaveAsync(id, Secret, server.Now, new PlayerMovie("Q3", 1800, 40), new PlayerMovie("Q1", 1200, 40));

        var ranking = await server.ReadRankingAsync();

        Assert.Equal(1, ranking.Players);
        Assert.Equal(["Q3", "Q1"], ranking.Movies.Select(movie => movie.Id));
    }

    [Fact]
    public async Task Save_WithAnotherSecret_IsRefused()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "1"));
        var id = NewId();
        await server.SaveAsync(id, Secret, server.Now, Movies);

        var save = await server.SaveAsync(id, "un-autre", server.Now, new PlayerMovie("Q9", 1800, 90), new PlayerMovie("Q8", 1200, 90));
        var withdraw = await server.WithdrawAsync(id, "un-autre", server.Now);
        var anonymous = await server.SaveAsync(NewId(), null, server.Now, Movies);

        Assert.Equal(HttpStatusCode.Unauthorized, save.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withdraw.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(3, (await server.ReadRankingAsync()).Movies.Count);
    }

    [Fact]
    public async Task Withdraw_ErasesTheScores_UntilThePlayerAcceptsAgain()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "1"));
        var id = NewId();
        var accepted = server.Now;
        await server.SaveAsync(id, Secret, accepted, Movies);
        server.Time.Advance(TimeSpan.FromHours(1));

        var withdraw = await server.WithdrawAsync(id, Secret, server.Now);
        var afterwards = await server.ReadRankingAsync();
        var fromAnotherDevice = await server.SaveAsync(id, Secret, accepted, Movies);
        server.Time.Advance(TimeSpan.FromHours(1));
        var acceptedAgain = await server.SaveAsync(id, Secret, server.Now, Movies);

        Assert.Equal(HttpStatusCode.NoContent, withdraw.StatusCode);
        Assert.Empty(afterwards.Movies);
        Assert.Equal(HttpStatusCode.Gone, fromAnotherDevice.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, acceptedAgain.StatusCode);
        Assert.Equal(3, (await server.ReadRankingAsync()).Movies.Count);
    }

    [Fact]
    public async Task Withdraw_AnUnknownPlayer_IsFine()
    {
        await using var server = await LocalPlayersServer.StartAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await server.WithdrawAsync(NewId(), Secret, server.Now)).StatusCode);
    }

    [Fact]
    public async Task Save_InvalidScores_IsRefused()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MaxMovies", "3"));

        await RefuseAsync(new PlayerMovie("Titanic", 1500, 1));
        await RefuseAsync(new PlayerMovie("Q", 1500, 1));
        await RefuseAsync(new PlayerMovie(null, 1500, 1));
        await RefuseAsync(new PlayerMovie("Q1", 1e9, 1));
        await RefuseAsync(new PlayerMovie("Q1", 1500, 0));
        await RefuseAsync(new PlayerMovie("Q1", 1500, 1), new PlayerMovie("Q1", 1500, 1));
        await RefuseAsync([.. Movies, new PlayerMovie("Q4", 1500, 1)]);
        Assert.Equal(HttpStatusCode.BadRequest, (await server.SaveAsync("court", Secret, server.Now, Movies)).StatusCode);

        async Task RefuseAsync(params PlayerMovie[] movies) =>
            Assert.Equal(HttpStatusCode.BadRequest, (await server.SaveAsync(NewId(), Secret, server.Now, movies)).StatusCode);
    }

    [Fact]
    public async Task Save_TooManyNewPlayers_IsSlowedDown_ButKnownOnesPass()
    {
        await using var server = await LocalPlayersServer.StartAsync(("NewPlayersPerDay", "2"));
        var known = NewId();

        Assert.Equal(HttpStatusCode.NoContent, (await server.SaveAsync(known, Secret, server.Now, Movies)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.SaveAsync(NewId(), Secret, server.Now, Movies)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await server.SaveAsync(NewId(), Secret, server.Now, Movies)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.SaveAsync(known, Secret, server.Now, Movies)).StatusCode);
    }

    [Fact]
    public async Task Ranking_ForgetsPlayersGoneForLong()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "1"));
        await server.SaveAsync(NewId(), Secret, server.Now, Movies);
        server.Time.Advance(TimeSpan.FromDays(731));

        Assert.Equal(0, (await server.ReadRankingAsync()).Players);
    }

    [Fact]
    public async Task Ranking_CanBeCached()
    {
        await using var server = await LocalPlayersServer.StartAsync();
        await server.PublishAsync();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var first = await server.Client.GetAsync(new Uri("v1/ranking", UriKind.Relative), cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("v1/ranking", UriKind.Relative));
        request.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        using var second = await server.Client.SendAsync(request, cancellationToken);

        Assert.Equal(new CacheControlHeaderValue { Public = true, MaxAge = TimeSpan.FromHours(1) }, first.Headers.CacheControl);
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task SyncAddresses_AreNotServed()
    {
        await using var server = await LocalPlayersServer.StartAsync();

        using var response = await server.Client.PostAsync(
            new Uri("v1/groups", UriKind.Relative), new StringContent("{}"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static string NewId() => Guid.NewGuid().ToString("N");
}
