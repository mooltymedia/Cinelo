using Cinelo.Core.Cloud;
using Cinelo.Core.Catalog;
using Cinelo.Services;

namespace Cinelo.Mobile;

public sealed class MobileBackup(
    CloudBackup backup,
    ICloudStore store,
    MobileSettings settings,
    ICatalogSynchronizer catalogSynchronizer,
    ProfileSwitcher profiles)
{
    private const int NewInstallationDuelCount = 50;

    public event EventHandler? Changed
    {
        add => store.Changed += value;
        remove => store.Changed -= value;
    }

    public bool IsSupported => TryRead(() => store.IsSupported);

    public bool IsFull { get; private set; }

    public CloudBackupInfo? Own => TryRead(backup.FindOwn);

    public CloudBackupEntry? Other => TryRead(backup.FindOther);

    public Task<int> CountDuelsAsync() => backup.CountDuelsAsync();

    public async Task<CloudBackupEntry?> FindToOfferAsync()
    {
        if (!IsSupported || settings.IsBackupAnswered || Other is not { } entry)
        {
            return null;
        }

        var duelCount = await backup.CountDuelsAsync();
        return duelCount < NewInstallationDuelCount && entry.Info.DuelCount > duelCount ? entry : null;
    }

    public void Decline() => settings.IsBackupAnswered = true;

    public async Task RestoreAsync(CloudBackupEntry entry)
    {
        await Task.Run(async () =>
        {
            await backup.RestoreAsync(entry);
            await catalogSynchronizer.SynchronizeAsync();
        });
        settings.IsBackupAnswered = true;
        settings.IsWelcomeSeen = true;
        await profiles.CompleteImportAsync();
    }

    public async Task SaveAsync()
    {
        if (!IsSupported)
        {
            return;
        }

#if IOS
        var application = UIKit.UIApplication.SharedApplication;
        nint task = 0;
        task = application.BeginBackgroundTask(() => application.EndBackgroundTask(task));
#endif
        try
        {
            IsFull = await Task.Run(() => backup.SaveAsync()) == CloudBackupSaveResult.TooLarge || store.IsFull;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
#if IOS
        finally
        {
            application.EndBackgroundTask(task);
        }
#endif
    }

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
