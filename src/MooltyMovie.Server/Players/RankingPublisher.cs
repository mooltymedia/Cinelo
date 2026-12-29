using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MooltyMovie.Server.Players;

public sealed record PublishedRanking(byte[] Content, string Tag);

public sealed partial class RankingPublisher(
    PlayersStore store,
    IOptions<PlayersOptions> options,
    TimeProvider time,
    ILogger<RankingPublisher> logger) : BackgroundService
{
    private volatile PublishedRanking? _current;

    public PublishedRanking? Current => _current;

    public async Task PublishAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = time.GetUtcNow();
        await store.DeleteOldAsync(now.AddDays(-settings.KeepDays), cancellationToken);
        var ranking = await store.ComputeAsync(settings.MinPlayerDuels, settings.MinMoviePlayers, now, cancellationToken);
        var content = JsonSerializer.SerializeToUtf8Bytes(ranking, PlayersJsonContext.Default.PlayersRanking);
        _current = new PublishedRanking(content, $"\"{Convert.ToHexStringLower(SHA256.HashData(content))[..16]}\"");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.RankingMinutes), time);
        try
        {
            do
            {
                await TryPublishAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task TryPublishAsync(CancellationToken cancellationToken)
    {
        try
        {
            await PublishAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailure(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The players ranking could not be computed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
