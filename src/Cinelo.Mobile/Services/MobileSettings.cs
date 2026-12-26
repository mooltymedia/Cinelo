using Cinelo.Core.Configuration;

namespace Cinelo.Services;

public sealed class MobileSettings(CineloSettings settings, IPreferences preferences, ISoundPlayer soundPlayer)
{
    private const string SoundsKey = "sounds";
    private const string DuelStatsKey = "duel_stats";
    private const string WelcomeKey = "welcome_seen";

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

    public static void Load(CineloSettings settings, IPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(preferences);

        settings.Sounds = preferences.Get(SoundsKey, true);
        settings.ShowDuelStats = preferences.Get(DuelStatsKey, true);
    }
}
