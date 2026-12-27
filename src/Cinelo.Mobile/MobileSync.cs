using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;
using Cinelo.Core.Sync;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public sealed class MobileSync(
    SyncService sync,
    SyncRunner runner,
    ProfileSwitcher profiles,
    DuelViewModel duel,
    IMovieRepository movies,
    PosterUpdater posters,
    MobileSettings settings,
    CineloPaths paths)
{
    private static readonly TimeSpan LastPushTimeout = TimeSpan.FromSeconds(8);

    private readonly HashSet<long> _changedProfileIds = [];
    private SynchronizationContext? _context;
    private int _movieCount;
    private bool _isStarted;
    private bool _isApplying;

    public event EventHandler? Applied;

    public bool IsAvailable => sync.IsAvailable;

    public bool IsLinked => sync.IsLinked;

    private string DeviceLocation => $"{settings.InstallationId}|{paths.DatabasePath}";

    public async Task StartAsync()
    {
        if (_isStarted || !IsAvailable)
        {
            return;
        }

        _isStarted = true;
        _context = SynchronizationContext.Current;
        _movieCount = await movies.CountPresentAsync();
        sync.RemoteChangesApplied += (_, changes) =>
        {
            if (_context is null)
            {
                Receive(changes.ProfileIds);
            }
            else
            {
                _context.Post(_ => Receive(changes.ProfileIds), null);
            }
        };
        await sync.InitializeAsync(DeviceLocation);
        runner.Start();
    }

    public void Resume()
    {
        if (_isStarted)
        {
            runner.Start();
        }
    }

    public Task PauseAsync() => !_isStarted
        ? Task.CompletedTask
        : BackgroundWork.RunAsync(async () =>
        {
            await runner.StopAsync();
            using var timeout = new CancellationTokenSource(LastPushTimeout);
            try
            {
                await Task.Run(() => sync.PushAsync(timeout.Token));
            }
            catch (Exception exception) when (exception is OperationCanceledException or SyncServerException)
            {
                System.Diagnostics.Trace.TraceInformation(exception.GetType().Name);
            }
        });

    public async Task ReplaceDatabaseAsync(Func<Task> replace)
    {
        ArgumentNullException.ThrowIfNull(replace);

        await runner.StopAsync();
        try
        {
            await replace();
        }
        finally
        {
            if (_isStarted)
            {
                await sync.InitializeAsync(DeviceLocation);
                runner.Start();
            }
        }
    }

    private void Receive(IReadOnlyList<long> profileIds)
    {
        _changedProfileIds.UnionWith(profileIds);
        if (!_isApplying)
        {
            _ = ApplyAsync();
        }
    }

    private async Task ApplyAsync()
    {
        _isApplying = true;
        try
        {
            while (_changedProfileIds.Count > 0)
            {
                while (duel.IsWorking)
                {
                    await Task.Delay(100);
                }

                var profileIds = _changedProfileIds.ToHashSet();
                _changedProfileIds.Clear();

                if (!await profiles.RefreshAfterRemoteChangesAsync() && profileIds.Contains(profiles.Current.Id))
                {
                    await duel.ReloadAfterRemoteChangesAsync();
                }

                var movieCount = await movies.CountPresentAsync();
                if (movieCount > _movieCount)
                {
                    posters.Start();
                }

                _movieCount = movieCount;
                Applied?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
        finally
        {
            _isApplying = false;
        }
    }
}
