using MooltyMovie.Core.Cloud;
using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Services;

public sealed class MobileSettings(MooltyMovieSettings settings, IPreferences preferences, ISoundPlayer soundPlayer) : ICloudBackupState
{
    private const string SoundsKey = "sounds";
    private const string DuelStatsKey = "duel_stats";
    private const string WelcomeKey = "welcome_seen";
    private const string BackupAnsweredKey = "backup_answered";
    private const string LockedBackupKey = "backup_locked_seen";
    private const string BackupPausedKey = "backup_paused";
    private const string BackupRefusedKey = "backup_refused";
    private const string InstallationKey = "installation_id";

    private string? _installationId;

    public bool Sounds
    {
        get => settings.Sounds;
        set
        {
            settings.Sounds = value;
            preferences.Set(SoundsKey, value);
            if (value)
            {
                soundPlayer.Prepare();
            }
            else
            {
                soundPlayer.StopAll();
            }
        }
    }

    public bool DuelStats
    {
        get => settings.ShowDuelStats;
        set
        {
            settings.ShowDuelStats = value;
            preferences.Set(DuelStatsKey, value);
        }
    }

    public bool IsWelcomeSeen
    {
        get => preferences.Get(WelcomeKey, false);
        set => preferences.Set(WelcomeKey, value);
    }

    public bool IsBackupAnswered
    {
        get => preferences.Get(BackupAnsweredKey, false);
        set => preferences.Set(BackupAnsweredKey, value);
    }

    public bool IsLockedBackupSeen
    {
        get => preferences.Get(LockedBackupKey, false);
        set => preferences.Set(LockedBackupKey, value);
    }

    public bool IsBackupPaused
    {
        get => preferences.Get(BackupPausedKey, false);
        set => preferences.Set(BackupPausedKey, value);
    }

    public bool IsBackupRefused
    {
        get => preferences.Get(BackupRefusedKey, false);
        set => preferences.Set(BackupRefusedKey, value);
    }

    public string InstallationId => _installationId ??= ReadInstallationId();

    public static void Load(MooltyMovieSettings settings, IPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(preferences);

        settings.Sounds = preferences.Get(SoundsKey, true);
        settings.ShowDuelStats = preferences.Get(DuelStatsKey, true);
    }

#if ANDROID
    private string ReadInstallationId()
    {
        var path = Path.Combine(Platform.AppContext.NoBackupFilesDir!.AbsolutePath, InstallationKey);
        if (File.Exists(path) && File.ReadAllText(path) is { Length: > 0 } value)
        {
            return value;
        }

        value = Guid.NewGuid().ToString("N");
        File.WriteAllText(path, value);
        preferences.Remove(InstallationKey);
        return value;
    }
#else
    private string ReadInstallationId()
    {
        var value = preferences.Get(InstallationKey, string.Empty);
        if (value.Length == 0)
        {
            value = Guid.NewGuid().ToString("N");
            preferences.Set(InstallationKey, value);
        }

        return value;
    }
#endif
}
