namespace Cinelo.Core.Configuration;

public sealed class CineloSettings
{
    public const string SectionName = "Cinelo";

    public string MoviesDirectory { get; set; } = string.Empty;

    public string DataDirectory { get; set; } = string.Empty;

    public string TmdbApiKey { get; set; } = string.Empty;

    public string TmdbLanguage { get; set; } = "fr-FR";

    public bool OfficialPosters { get; set; } = true;

    public bool QuickKeyboardChoice { get; set; }

    public bool ShowDuelStats { get; set; }

    public bool Animations { get; set; } = true;

    public bool Sounds { get; set; } = true;
}
