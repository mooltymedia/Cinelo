using Cinelo.Core.Configuration;
using Cinelo.Core.Localization;
using Cinelo.Core.Metadata;
using Cinelo.Core.Tmdb;
using Cinelo.ViewModels;

namespace Cinelo.Services;

public sealed class PosterUpdater(IMetadataUpdater updater, ITmdbClient tmdbClient, CineloSettings settings)
{
    private bool _hasStarted;
    private bool _isRunning;
    private bool _isRequested;
    private bool _hasFailures;

    public event EventHandler? StatusChanged;

    public event EventHandler? PostersChanged;

    public string Status { get; private set; } = string.Empty;

    public void StartOnce()
    {
        if (!_hasStarted)
        {
            Start();
        }
    }

    public void Resume()
    {
        if (_hasStarted && (_isRunning || _hasFailures))
        {
            Start();
        }
    }

    public async void Start()
    {
        _hasStarted = true;
        _isRequested = true;
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        try
        {
            while (_isRequested)
            {
                _isRequested = false;
                await RunAsync();
            }
        }
        catch (Exception exception)
        {
            _hasFailures = true;
            System.Diagnostics.Trace.TraceError(exception.ToString());
            Show(TextFormat.Fill(Strings.Common_Error, exception.Message));
        }
        finally
        {
            _isRunning = false;
        }
    }

    private async Task RunAsync()
    {
        _hasFailures = false;
        if (!tmdbClient.IsConfigured)
        {
            Show(string.Empty);
            return;
        }

        var isReporting = true;
        var progress = new Progress<MetadataProgress>(value =>
        {
            if (isReporting && value.Total > 0)
            {
                Show(TextFormat.Fill(Strings.Status_MetadataProgress, value.Processed, value.Total));
            }
        });

        var result = await Task.Run(() => updater.UpdateAsync(progress));
        isReporting = false;
        _hasFailures = result.FailedCount > 0;
        var isRefused = _hasFailures && result.PostersSavedCount == 0 && await IsKeyRefusedAsync();
        Show(isRefused ? Strings.Settings_KeyRefused : string.Join(" · ", MetadataStatus.Describe(result)));

        var refreshedCount = _hasFailures ? 0 : await Task.Run(() => updater.RefreshExpiredAsync());
        if (result.PostersSavedCount > 0 || result.MetadataUpdatedCount > 0 || refreshedCount > 0)
        {
            PostersChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task<bool> IsKeyRefusedAsync()
    {
        try
        {
            return !await tmdbClient.IsApiKeyValidAsync(settings.TmdbApiKey);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private void Show(string status)
    {
        Status = status.Length == 0 ? status : char.ToUpper(status[0], TextFormat.Culture) + status[1..];
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }
}
