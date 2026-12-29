using System.Diagnostics;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Data;
using MooltyMovie.Core.Data.Migrations;

namespace MooltyMovie.Core.Cloud;

public sealed class AutomaticBackup : IDisposable
{
    public const string InstallationFileName = "installation.txt";

    private const int Capacity = 50_000_000;

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly CloudBackup _backup;
    private readonly string _installationPath;
    private readonly string _installationId;
    private readonly TimeProvider _timeProvider;
    private readonly CancellationTokenSource _stopping = new();

    private Task _saving = Task.CompletedTask;

    public AutomaticBackup(
        string directory,
        MooltyMoviePaths paths,
        ISqliteConnectionFactory connectionFactory,
        IDatabaseMigrator migrator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(paths);

        _timeProvider = timeProvider;
        _installationPath = Path.Combine(paths.DataDirectory, InstallationFileName);
        IsConfirmed = File.Exists(_installationPath);
        _installationId = IsConfirmed ? File.ReadAllText(_installationPath).Trim() : Guid.NewGuid().ToString("N");
        _backup = new CloudBackup(
            new FolderCloudStore(directory),
            connectionFactory,
            migrator,
            _installationId,
            Path.Combine(paths.BackupsDirectory, "work"),
            paths.BackupsDirectory,
            timeProvider,
            keepsLink: false,
            Capacity);
    }

    public bool IsConfirmed { get; private set; }

    public async Task<CloudBackupEntry?> FindToOfferAsync(CancellationToken cancellationToken = default)
    {
        if (IsConfirmed || await _backup.CountDuelsAsync(cancellationToken) > 0)
        {
            return null;
        }

        return await Task.Run(_backup.FindOther, cancellationToken);
    }

    public Task RestoreAsync(CloudBackupEntry entry, CancellationToken cancellationToken = default) =>
        Task.Run(() => _backup.RestoreAsync(entry, cancellationToken), cancellationToken);

    public void Confirm()
    {
        if (!IsConfirmed)
        {
            File.WriteAllText(_installationPath, _installationId);
            IsConfirmed = true;
        }
    }

    public void Start()
    {
        if (IsConfirmed)
        {
            _saving = Task.Run(() => SaveRegularlyAsync(_stopping.Token));
        }
    }

    public async Task StopAsync()
    {
        await _stopping.CancelAsync();
        await _saving;
        if (IsConfirmed)
        {
            await TrySaveAsync(CancellationToken.None);
        }
    }

    public void Dispose()
    {
        _stopping.Dispose();
        _backup.Dispose();
    }

    private async Task SaveRegularlyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(Interval, _timeProvider);
            do
            {
                await TrySaveAsync(cancellationToken);
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _backup.SaveAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Trace.TraceError(exception.ToString());
        }
    }
}
