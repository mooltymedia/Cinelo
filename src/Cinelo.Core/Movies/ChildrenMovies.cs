namespace Cinelo.Core.Movies;

public static class ChildrenMovies
{
    private const int AnimationTmdbId = 16;
    private const int FamilyTmdbId = 10751;
    private const string AnimationGenre = "Animation";
    private const string FamilyGenre = "Familial";

    public static IReadOnlyList<string> Genres { get; } = [AnimationGenre, FamilyGenre];

    public static string StoredGenreName(int tmdbGenreId, string name) => tmdbGenreId switch
    {
        AnimationTmdbId => AnimationGenre,
        FamilyTmdbId => FamilyGenre,
        _ => name,
    };

    public static bool MatchesGenres(string? genres) =>
        !string.IsNullOrWhiteSpace(genres)
        && genres
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(genre => Genres.Contains(genre, StringComparer.OrdinalIgnoreCase));
}
