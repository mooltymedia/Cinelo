namespace Cinelo.Core.Movies;

public static class ChildrenMovies
{
    public static IReadOnlyList<string> Genres { get; } = ["Animation", "Familial"];

    public static bool MatchesGenres(string? genres) =>
        !string.IsNullOrWhiteSpace(genres)
        && genres
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(genre => Genres.Contains(genre, StringComparer.OrdinalIgnoreCase));
}
