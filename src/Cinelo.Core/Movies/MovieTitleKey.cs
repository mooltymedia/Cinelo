namespace Cinelo.Core.Movies;

public readonly record struct MovieTitleKey(string Title, int? ReleaseYear)
{
    public static MovieTitleKey Create(string title, int? releaseYear)
    {
        ArgumentNullException.ThrowIfNull(title);

        return new MovieTitleKey(
            string.Concat(title.Where(char.IsLetterOrDigit)).ToUpperInvariant(),
            releaseYear);
    }
}
