using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace MooltyMovie.Server.Players;

public static class PlayersServer
{
    public const string Role = "players";

    public const string RoleKey = $"{ServerOptions.SectionName}:Role";

    private const int MaxMovieIdLength = 20;
    private const double MaxElo = 10_000;
    private const int MaxMovieDuels = 1_000_000;

    private static readonly TimeSpan ClockTolerance = TimeSpan.FromDays(1);

    public static WebApplication Create(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure?.Invoke(builder);

        var section = builder.Configuration.GetSection(ServerOptions.SectionName);
        var options = section.Get<PlayersOptions>() ?? new PlayersOptions();

        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = options.MaxBodyBytes);
        builder.Services.Configure<PlayersOptions>(section);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<PlayersStore>();
        builder.Services.AddSingleton<RankingPublisher>();
        builder.Services.AddHostedService(services => services.GetRequiredService<RankingPublisher>());
        builder.Services.AddSingleton(PartitionedRateLimiter.Create<HttpContext, string>(
            context => ServerSetup.Window(context, options.NewPlayersPerDay, TimeSpan.FromDays(1))));
        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                context => ServerSetup.Window(context, options.RequestsPerMinute, TimeSpan.FromMinutes(1)));
        });

        var app = builder.Build();
        app.Services.GetRequiredService<PlayersStore>().Initialize();

        if (options.TrustProxy)
        {
            app.UseClientAddress();
        }

        app.UseRateLimiter();
        app.MapGet("/", () => Results.Text($"MooltyMovie players {ServerSetup.Version}"));
        app.MapGet("/v1/ranking", ReadRanking);
        app.MapPut("/v1/players/{id}", SaveAsync);
        app.MapDelete("/v1/players/{id}", WithdrawAsync);
        return app;
    }

    private static IResult ReadRanking(HttpContext context, RankingPublisher publisher, IOptions<PlayersOptions> options)
    {
        if (publisher.Current is not { } ranking)
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        context.Response.Headers.CacheControl =
            string.Create(CultureInfo.InvariantCulture, $"public, max-age={options.Value.RankingMinutes * 60}");
        return Results.Bytes(
            ranking.Content, "application/json; charset=utf-8", entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue(new StringSegment(ranking.Tag)));
    }

    private static async Task<IResult> SaveAsync(
        string id,
        PlayerScoresRequest request,
        HttpContext context,
        PlayersStore store,
        PartitionedRateLimiter<HttpContext> newPlayers,
        IOptions<PlayersOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (ServerSetup.ReadToken(context) is not { } secret)
        {
            return Results.Unauthorized();
        }

        if (!ServerSetup.IsId(id) || !AreValid(request.Movies, options.Value.MaxMovies))
        {
            return Results.BadRequest();
        }

        if (!await store.ExistsAsync(id, cancellationToken))
        {
            using var lease = newPlayers.AttemptAcquire(context);
            if (!lease.IsAcquired)
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }
        }

        var now = time.GetUtcNow();
        return await store.SaveAsync(
            id, ServerSetup.HashToken(secret), request.Movies!, Clamp(request.AcceptedAt, now), now, cancellationToken) switch
        {
            SaveResult.Saved => Results.NoContent(),
            SaveResult.Withdrawn => Results.StatusCode(StatusCodes.Status410Gone),
            _ => Results.Unauthorized(),
        };
    }

    private static async Task<IResult> WithdrawAsync(
        string id, long? at, HttpContext context, PlayersStore store, TimeProvider time, CancellationToken cancellationToken)
    {
        if (!ServerSetup.IsId(id) || ServerSetup.ReadToken(context) is not { } secret)
        {
            return Results.Unauthorized();
        }

        var now = time.GetUtcNow();
        return await store.WithdrawAsync(
            id, ServerSetup.HashToken(secret), Clamp(at ?? now.ToUnixTimeSeconds(), now), now, cancellationToken)
                ? Results.NoContent()
                : Results.Unauthorized();
    }

    private static long Clamp(long timestamp, DateTimeOffset now) => Math.Min(timestamp, (now + ClockTolerance).ToUnixTimeSeconds());

    private static bool AreValid(IReadOnlyList<PlayerMovie>? movies, int maxMovies)
    {
        if (movies is null || movies.Count > maxMovies)
        {
            return false;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        return movies.All(movie =>
            movie is { Elo: >= -MaxElo and <= MaxElo, Duels: > 0 and <= MaxMovieDuels }
            && IsMovieId(movie.Id)
            && ids.Add(movie.Id!));
    }

    private static bool IsMovieId(string? id) =>
        id is { Length: > 1 and <= MaxMovieIdLength } && id[0] == 'Q' && id.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;
}
