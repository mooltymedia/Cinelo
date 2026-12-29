using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Cloud;
using MooltyMovie.Services;

namespace MooltyMovie.Mobile;

public sealed class MobileBackup(
    CloudBackup backup,
    ICloudStore store,
    MobileSettings settings,
    ICatalogSynchronizer catalogSynchronizer,
    ProfileSwitcher profiles,
    MobileSync sync)
{
    private const int NewInstallationDuelCount = 50;

    public event EventHandler? Changed
    {
        add => store.Changed += value;
        remove => store.Changed -= value;
    }

    public bool IsSupported => TryRead(() => store.IsSupported);

    public bool IsFull => backup.IsFull;

    public bool IsPaused => backup.IsPaused;

    public bool HasCopies => TryRead(() => backup.HasCopies);

    public CloudBackupInfo? Own => TryRead(backup.FindOwn);

    public CloudBackupEntry? Other => sync.IsLinked ? null : TryRead(backup.FindOther);

    public bool IsLocked => !sync.IsLinked && Other is null && TryRead(backup.HasLockedCopy);

    public bool Contains(CloudBackupEntry entry) => TryRead(() => backup.Contains(entry));

    public Task<int> CountDuelsAsync() => backup.CountDuelsAsync();

    public async Task<CloudBackupEntry?> FindToOfferAsync()
    {
        if (!IsSupported || settings.IsBackupAnswered || sync.IsLinked || Other is not { } entry)
        {
            return null;
        }

        var duelCount = await backup.CountDuelsAsync();
        return duelCount < NewInstallationDuelCount && entry.Info.DuelCount > duelCount ? entry : null;
    }

    public async Task<bool> IsLockedToShowAsync() =>
        !settings.IsBackupAnswered && !settings.IsLockedBackupSeen && IsLocked && await backup.CountDuelsAsync() == 0;

    public void Decline() => settings.IsBackupAnswered = true;

    public void DeclineLocked() => settings.IsLockedBackupSeen = true;

    public async Task RestoreAsync(CloudBackupEntry entry)
    {
        await sync.ReplaceDatabaseAsync(() => Task.Run(async () =>
        {
            await backup.RestoreAsync(entry);
            await catalogSynchronizer.SynchronizeAsync();
        }));
        settings.IsBackupAnswered = true;
        settings.IsWelcomeSeen = true;
        await profiles.ReloadAsync();
    }

    public async Task SaveAsync()
    {
        if (!IsSupported)
        {
            return;
        }

        await BackgroundWork.RunAsync(() => Task.Run(() => backup.SaveAsync()));
    }

    public Task EraseAsync() => Task.Run(() => backup.EraseAsync());

    public Task ResumeAsync() => BackgroundWork.RunAsync(() => Task.Run(() => backup.ResumeAsync()));

    private static T? TryRead<T>(Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
            return default;
        }
    }
}
