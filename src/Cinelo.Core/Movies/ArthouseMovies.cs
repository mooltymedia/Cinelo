namespace Cinelo.Core.Movies;

public static class ArthouseMovies
{
    private const int LastClassicYear = 1969;

    private static readonly HashSet<string> AlwaysGenres = new(["Histoire", "Documentaire"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> BlockingGenres = new(
        ["Action", "Science-Fiction", "Horreur", "Fantastique", "Animation", "Familial"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> LiteraryTitles = new(
        [
            "Antigone", "Cyrano de Bergerac", "Dom Juan", "Germinal", "Hamlet", "L'avare", "L'Odyssée",
            "Le Bourgeois gentilhomme", "Le Comte de Monte-Cristo", "Le Grand Meaulnes", "Le Malade imaginaire",
            "Le roi se meurt", "Les Aventures de Huckleberry Finn", "Les Misérables", "Madame Bovary",
            "Orgueil et Préjugés", "Roméo et Juliette", "Tartuffe",
        ],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> Directors = new(
        [
            "Agnès Varda", "Akira Kurosawa", "Alain Resnais", "Alfred Hitchcock", "Andreï Tarkovski", "Ang Lee",
            "Arnaud Desplechin", "Bertrand Tavernier", "Billy Wilder", "Bong Joon Ho", "Cédric Klapisch", "Céline Sciamma",
            "Charlie Chaplin", "Claude Chabrol", "Claude Sautet", "David Lean", "David Lynch", "Denis Villeneuve",
            "Éric Rohmer", "Federico Fellini", "François Ozon", "François Truffaut", "Fritz Lang", "Gus Van Sant",
            "Hayao Miyazaki", "Ingmar Bergman", "Isao Takahata", "Jacques Audiard", "Jacques Demy", "Jacques Tati",
            "Jane Campion", "Jean Cocteau", "Jean Renoir", "Jean-Jacques Annaud", "Jean-Luc Godard", "Jean-Pierre Jeunet",
            "Jean-Pierre Melville", "Jim Jarmusch", "Joseph L. Mankiewicz", "Justine Triet", "Ken Loach", "Laurent Cantet",
            "Louis Malle", "Luchino Visconti", "Marcel Carné", "Marcel Pagnol", "Marjane Satrapi", "Martin Scorsese",
            "Michael Haneke", "Michel Gondry", "Miloš Forman", "Orson Welles", "Pedro Almodóvar", "Robert Bresson",
            "Roman Polanski", "Sergio Leone", "Sofia Coppola", "Stanley Kubrick", "Stefan Liberski", "Stephen Frears",
            "Terrence Malick", "Todd Haynes", "Wes Anderson", "William Wyler", "Wim Wenders", "Wong Kar-Wai",
            "Woody Allen", "Xavier Dolan",
        ],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<int> CultTmdbIds =
    [
        11, 13, 18, 62, 78, 85, 89, 98, 101, 105, 120, 121, 122, 162, 238, 278, 329, 348, 578, 601, 603, 680, 866, 872, 1366, 1891, 1892,
        14645, 19995, 157336, 345775, 823219,
    ];

    private static readonly HashSet<int> MainstreamTmdbIds =
    [
        166, 1246, 1367, 1371, 1374, 1375, 8065, 8265, 14040, 17465, 52286, 133469,
    ];

    public static bool Matches(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        if (movie.TmdbId is { } tmdbId)
        {
            if (MainstreamTmdbIds.Contains(tmdbId))
            {
                return false;
            }

            if (CultTmdbIds.Contains(tmdbId))
            {
                return true;
            }
        }

        if (LiteraryTitles.Contains(movie.Title.Trim().Replace('’', '\'')) || Split(movie.Director).Any(Directors.Contains))
        {
            return true;
        }

        var genres = Split(movie.Genres);
        if (genres.Any(AlwaysGenres.Contains))
        {
            return true;
        }

        if (movie.ReleaseYear <= LastClassicYear)
        {
            return !genres.Contains("Animation", StringComparer.OrdinalIgnoreCase)
                && !genres.Contains("Familial", StringComparer.OrdinalIgnoreCase);
        }

        return genres.Contains("Drame", StringComparer.OrdinalIgnoreCase) && !genres.Any(BlockingGenres.Contains);
    }

    private static string[] Split(string? values) =>
        values?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
}
