using Cinelo.Core.Configuration;

namespace Cinelo.Services;

public sealed class MobileSettings(CineloSettings settings, IPreferences preferences, ISecureStorage secureStorage, ISoundPlayer soundPlayer)
{
    private const string SoundsKey = "sounds";
    private const string DuelStatsKey = "duel_stats";
    private const string OfficialPostersKey = "official_posters";
    private const string HasTmdbKeyKey = "has_tmdb_key";
    private const string TmdbKeyKey = "tmdb_key";
    private const string WelcomeKey = "welcome_seen";
    private const string BackupAnsweredKey = "backup_answered";
    private const string InstallationKey = "installation_id";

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

    public bool OfficialPosters
    {
        get => settings.OfficialPosters;
        set
        {
            settings.OfficialPosters = value;
            preferences.Set(OfficialPostersKey, value);
        }
    }

    public string TmdbKey => settings.TmdbApiKey;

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

    public string InstallationId
    {
        get
        {
            var value = preferences.Get(InstallationKey, string.Empty);
            if (value.Length == 0)
            {
                value = Guid.NewGuid().ToString("N");
                preferences.Set(InstallationKey, value);
            }

            return value;
        }
    }

    public async Task LoadTmdbKeyAsync()
    {
        if (!preferences.Get(HasTmdbKeyKey, false))
        {
            return;
        }

        try
        {
            settings.TmdbApiKey = await secureStorage.GetAsync(TmdbKeyKey) ?? string.Empty;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.GetType().Name);
        }
    }

    public async Task SaveTmdbKeyAsync(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var key = value.Trim();
        if (key.Length == 0)
        {
            secureStorage.Remove(TmdbKeyKey);
        }
        else
        {
            await secureStorage.SetAsync(TmdbKeyKey, key);
        }

        settings.TmdbApiKey = key;
        preferences.Set(HasTmdbKeyKey, key.Length > 0);
    }

    public static void Load(CineloSettings settings, IPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(preferences);

        settings.Sounds = preferences.Get(SoundsKey, true);
        settings.ShowDuelStats = preferences.Get(DuelStatsKey, true);
        settings.OfficialPosters = preferences.Get(OfficialPostersKey, true);
    }
}
