using Cinelo.Core.Metadata;

namespace Cinelo.Services;

public sealed class PosterUpdater(IMetadataUpdater updater)
{
    private bool _hasStarted;
    private bool _isRunning;
    private bool _isRequested;
    private bool _hasFailures;

    public event EventHandler? PostersChanged;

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
                var result = await Task.Run(() => updater.UpdateAsync());
                _hasFailures = result.FailedCount > 0;
                if (result.PostersSavedCount > 0)
                {
                    PostersChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }
        catch (Exception exception)
        {
            _hasFailures = true;
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
        finally
        {
            _isRunning = false;
        }
    }
}
