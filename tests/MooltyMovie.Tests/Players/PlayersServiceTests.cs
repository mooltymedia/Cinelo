using System.Text;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Players;
using MooltyMovie.Tests.Data;

namespace MooltyMovie.Tests.Players;

public sealed class PlayersServiceTests : IDisposable
{
    private const string Ranking = """{"computedAt":1,"players":25,"movies":[{"id":"Q1","score":0.8,"players":22},{"id":"Q2","score":0.6,"players":21}]}""";

    private readonly TemporaryDatabase _database = new();
    private readonly FakePlayersServer _server = new();
    private readonly MutableTimeProvider _time = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly PlayersStore _store;
    private readonly PlayersService _service;

    public PlayersServiceTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System).MigrateAsync().GetAwaiter().GetResult();
        _store = new PlayersStore(_database.ConnectionFactory);
        _service = new PlayersService(_store, _server, _time);
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private long Now => _time.GetUtcNow().ToUnixTimeSeconds();

    [Fact]
    public async Task WithoutServer_NothingIsAskedNorShown()
    {
        using var service = new PlayersService(_store, null, _time);
        await service.InitializeAsync(CancellationToken);
        await service.RefreshAsync(CancellationToken);

        Assert.False(service.IsAvailable);
        Assert.False(service.NeedsAnswer);
    }

    [Fact]
    public async Task BeforeTheAnswer_NothingIsSentButTheRankingIsRead()
    {
        await AddProfileAsync(1, 40);
        await _service.InitializeAsync(CancellationToken);

        await _service.RefreshAsync(CancellationToken);

        Assert.True(_service.NeedsAnswer);
        Assert.Empty(_server.Saved);
        Assert.Empty(_server.Withdrawn);
        Assert.Equal(1, _server.Reads);
    }

    [Fact]
    public async Task AfterRefusing_NothingIsSent()
    {
        await AddProfileAsync(1, 40);
        await _service.InitializeAsync(CancellationToken);
        await _service.AnswerAsync(false, CancellationToken);

        await _service.RefreshAsync(CancellationToken);

        Assert.False(_service.NeedsAnswer);
        Assert.Empty(_server.Saved);
    }

    [Fact]
    public async Task AfterAccepting_SendsAtMostOnceADayAndOnlyChanges()
    {
        await AddProfileAsync(1, 40);
        await AcceptAsync();
        await _service.RefreshAsync(CancellationToken);
        var (_, acceptedAt, movies) = Assert.Single(_server.Saved);
        Assert.Equal(Now, acceptedAt);
        Assert.Equal([new PlayerScore("Q1", 1600, 40), new PlayerScore("Q2", 1400, 40)], movies);

        await _database.ExecuteAsync("UPDATE profile_movies SET duel_count = 41, win_count = win_count + 1 WHERE elo_rating = 1600;");
        _time.Advance(TimeSpan.FromHours(2));
        await _service.RefreshAsync(CancellationToken);
        Assert.Single(_server.Saved);

        _time.Advance(TimeSpan.FromDays(1));
        await _service.RefreshAsync(CancellationToken);
        Assert.Equal(2, _server.Saved.Count);

        _time.Advance(TimeSpan.FromDays(1));
        await _service.RefreshAsync(CancellationToken);
        Assert.Equal(2, _server.Saved.Count);
    }

    [Fact]
    public async Task ProfileWithFewDuels_IsNotSent()
    {
        await AddProfileAsync(1, 29);
        await AcceptAsync();

        await _service.RefreshAsync(CancellationToken);

        Assert.Empty(_server.Saved);
    }

    [Fact]
    public async Task Stopping_ErasesTheScores_EvenAfterBeingOffline()
    {
        await AddProfileAsync(1, 40);
        await AcceptAsync();
        await _service.RefreshAsync(CancellationToken);
        var player = _server.Saved.Single().Player;

        _time.Advance(TimeSpan.FromMinutes(1));
        await _service.AnswerAsync(false, CancellationToken);
        _server.IsOffline = true;
        await _service.RefreshAsync(CancellationToken);
        Assert.Empty(_server.Withdrawn);

        _server.IsOffline = false;
        await _service.RefreshAsync(CancellationToken);
        await _service.RefreshAsync(CancellationToken);
        Assert.Equal((player, Now), Assert.Single(_server.Withdrawn));
    }

    [Fact]
    public async Task StoppedOnAnotherDevice_StopsHereToo()
    {
        await AddProfileAsync(1, 40);
        await AcceptAsync();
        _server.Result = PlayersSendResult.Withdrawn;

        await _service.RefreshAsync(CancellationToken);

        Assert.False(_service.IsShared);
        Assert.False(_service.NeedsAnswer);
    }

    [Fact]
    public async Task DeletedProfile_IsEmptiedOnTheServer()
    {
        await AddProfileAsync(1, 40);
        await AcceptAsync();
        await _service.RefreshAsync(CancellationToken);
        var player = _server.Saved.Single().Player;
        await _database.ExecuteAsync($"UPDATE profiles SET sync_id = '{new string('b', 32)}'; UPDATE profile_movies SET duel_count = 0, win_count = 0;");

        await _service.RefreshAsync(CancellationToken);

        Assert.Equal(2, _server.Saved.Count);
        Assert.Equal(player, _server.Saved[1].Player);
        Assert.Empty(_server.Saved[1].Movies);
        Assert.Empty(await _store.ReadSentAsync(CancellationToken));
    }

    [Fact]
    public async Task Ranking_StaysOffline_AndIsAskedAgainWithItsTag()
    {
        _server.Download = new PlayersDownload(Encoding.UTF8.GetBytes(Ranking), "\"v1\"");
        await _service.RefreshAsync(CancellationToken);
        await _service.RefreshAsync(CancellationToken);
        Assert.Equal(1, _server.Reads);

        using var restarted = new PlayersService(_store, new FakePlayersServer { IsOffline = true }, _time);
        await restarted.InitializeAsync(CancellationToken);
        var state = await _store.ReadStateAsync(CancellationToken);
        Assert.Equal(2, PlayersRanking.FromJson(state.Ranking)!.Movies.Count);

        _time.Advance(TimeSpan.FromHours(7));
        await _service.RefreshAsync(CancellationToken);
        Assert.Equal("\"v1\"", _server.LastTag);
    }

    [Fact]
    public async Task UnreadableRanking_KeepsTheLastOne()
    {
        _server.Download = new PlayersDownload(Encoding.UTF8.GetBytes(Ranking), "\"v1\"");
        await _service.RefreshAsync(CancellationToken);
        _time.Advance(TimeSpan.FromHours(7));
        _server.Download = new PlayersDownload("<html>"u8.ToArray(), "\"v2\"");

        await _service.RefreshAsync(CancellationToken);

        Assert.Equal("\"v1\"", (await _store.ReadStateAsync(CancellationToken)).RankingTag);
    }

    [Fact]
    public async Task RestoredBackup_KeepsTheLastAnswerAndWhatToErase()
    {
        _server.Download = new PlayersDownload(Encoding.UTF8.GetBytes(Ranking), "\"v1\"");
        await AddProfileAsync(1, 40);
        await AcceptAsync();
        await _service.RefreshAsync(CancellationToken);
        _time.Advance(TimeSpan.FromMinutes(1));
        await _service.AnswerAsync(false, CancellationToken);

        await _service.ReplaceDatabaseAsync(() => _database.ExecuteAsync(
            "UPDATE players_state SET is_shared = NULL, answered_at = 0, ranking = NULL, ranking_tag = NULL; DELETE FROM players_sent;"));
        await _service.RefreshAsync(CancellationToken);

        Assert.False(_service.NeedsAnswer);
        Assert.False(_service.IsShared);
        Assert.Single(_server.Withdrawn);
        Assert.NotNull((await _store.ReadStateAsync(CancellationToken)).Ranking);
    }

    [Fact]
    public async Task RealServer_ReceivesRanksAndErases()
    {
        await using var server = await LocalPlayersServer.StartAsync(("MinMoviePlayers", "1"));
        using var service = new PlayersService(_store, new HttpPlayersServer(server.Client), server.Time);
        await AddProfileAsync(1, 40);
        await service.InitializeAsync(CancellationToken);
        await service.AnswerAsync(true, CancellationToken);
        await service.RefreshAsync(CancellationToken);
        await server.PublishAsync();
        server.Time.Advance(TimeSpan.FromHours(7));
        await service.RefreshAsync(CancellationToken);

        var state = await _store.ReadStateAsync(CancellationToken);
        Assert.Equal(["Q1", "Q2"], PlayersRanking.FromJson(state.Ranking)!.Movies.Select(movie => movie.Id));
        server.Time.Advance(TimeSpan.FromHours(7));
        await service.RefreshAsync(CancellationToken);
        Assert.Equal(server.Now, (await _store.ReadStateAsync(CancellationToken)).RankingReadAt);

        await service.AnswerAsync(false, CancellationToken);
        await service.RefreshAsync(CancellationToken);
        Assert.Equal(0, (await server.ReadRankingAsync()).Players);
        Assert.Empty(await _store.ReadSentAsync(CancellationToken));

        server.Time.Advance(TimeSpan.FromMinutes(1));
        await service.AnswerAsync(true, CancellationToken);
        await service.RefreshAsync(CancellationToken);
        Assert.True(service.IsShared);
        Assert.Equal(1, (await server.ReadRankingAsync()).Players);
    }

    [Fact]
    public void Identity_HidesTheProfileIdentifier()
    {
        var syncId = new string('a', 32);
        var player = PlayerIdentity.ForProfile(syncId);

        Assert.Equal(player, PlayerIdentity.ForProfile(syncId));
        Assert.Matches("^[0-9a-f]{32}$", player.Id);
        Assert.NotEqual(player.Id, PlayerIdentity.ForProfile(new string('b', 32)).Id);
        Assert.DoesNotContain(syncId, player.Id + player.Secret, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _service.Dispose();
        _database.Dispose();
    }

    private async Task AcceptAsync()
    {
        await _service.InitializeAsync(CancellationToken);
        await _service.AnswerAsync(true, CancellationToken);
    }

    private async Task AddProfileAsync(long id, int duels) => await PlayersData.AddProfileAsync(_database, id, duels);

    private sealed class FakePlayersServer : IPlayersServer
    {
        public bool IsOffline { get; set; }

        public PlayersDownload? Download { get; set; }

        public PlayersSendResult Result { get; set; } = PlayersSendResult.Done;

        public int Reads { get; private set; }

        public string? LastTag { get; private set; }

        public List<(PlayerIdentity Player, long AcceptedAt, IReadOnlyList<PlayerScore> Movies)> Saved { get; } = [];

        public List<(PlayerIdentity Player, long At)> Withdrawn { get; } = [];

        public Task<PlayersDownload?> ReadRankingAsync(string? knownTag, CancellationToken cancellationToken = default)
        {
            ThrowWhenOffline();
            Reads++;
            LastTag = knownTag;
            return Task.FromResult(Download);
        }

        public Task<PlayersSendResult> SaveAsync(
            PlayerIdentity player, long acceptedAt, IReadOnlyList<PlayerScore> movies, CancellationToken cancellationToken = default)
        {
            ThrowWhenOffline();
            Saved.Add((player, acceptedAt, movies));
            return Task.FromResult(Result);
        }

        public Task<PlayersSendResult> WithdrawAsync(PlayerIdentity player, long withdrawnAt, CancellationToken cancellationToken = default)
        {
            ThrowWhenOffline();
            Withdrawn.Add((player, withdrawnAt));
            return Task.FromResult(PlayersSendResult.Done);
        }

        private void ThrowWhenOffline()
        {
            if (IsOffline)
            {
                throw new HttpRequestException("offline");
            }
        }
    }
}
