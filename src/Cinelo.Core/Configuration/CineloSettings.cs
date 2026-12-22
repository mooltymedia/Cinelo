namespace Cinelo.Core.Configuration;

public sealed class CineloSettings
{
    public const string SectionName = "Cinelo";

    public const string DefaultMoviesDirectory = @"\\NAS\Vidéos\Films";

    public string MoviesDirectory { get; set; } = DefaultMoviesDirectory;

    public string DataDirectory { get; set; } = string.Empty;

    public string TmdbApiKey { get; set; } = string.Empty;

    public string TmdbLanguage { get; set; } = "fr-FR";

    public bool QuickKeyboardChoice { get; set; }

    public bool ShowDuelStats { get; set; }

    public bool Animations { get; set; } = true;

    public bool Sounds { get; set; } = true;
}
