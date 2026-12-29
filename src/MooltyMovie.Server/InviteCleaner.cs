using Microsoft.Extensions.Options;

namespace MooltyMovie.Server;

public sealed partial class InviteCleaner(
    ServerStore store,
    IOptions<ServerOptions> options,
    TimeProvider time,
    ILogger<InviteCleaner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.InviteCleanupSeconds), time);
        try
        {
            do
            {
                await CleanAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task CleanAsync(CancellationToken cancellationToken)
    {
        try
        {
            await store.DeleteExpiredInvitesAsync(time.GetUtcNow(), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailure(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Expired invites could not be deleted.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
