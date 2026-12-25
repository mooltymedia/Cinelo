using Cinelo.Core.Catalog;
using Cinelo.Core.Movies;

namespace Cinelo.Core.Exchange;

internal static class MovieMatcher
{
    public static IReadOnlyList<long?> Match(IReadOnlyList<ProfileFileMovie> fileMovies, IReadOnlyList<Movie> movies)
    {
        var matches = new long?[fileMovies.Count];
        var taken = new HashSet<long>();

        var byCatalogId = movies.Where(movie => movie.CatalogId is not null).ToDictionary(movie => movie.CatalogId!, StringComparer.Ordinal);
        var byTmdbId = movies.Where(movie => movie.TmdbId is not null).ToDictionary(movie => movie.TmdbId!.Value);
        var byTitle = movies
            .SelectMany(movie => Keys(movie.Title, movie.CatalogId, movie.ReleaseYear).Select(key => (Key: key, Movie: movie)))
            .ToLookup(entry => entry.Key, entry => entry.Movie);

        Assign(file => file.CatalogId is { } id ? byCatalogId.GetValueOrDefault(id) : null);
        Assign(file => file.TmdbId is { } id ? byTmdbId.GetValueOrDefault(id) : null);
        Assign(file => Keys(file.Title!, file.CatalogId, file.ReleaseYear)
            .SelectMany(key => byTitle[key])
            .FirstOrDefault(movie => !taken.Contains(movie.Id)
                && (movie.TmdbId is null || file.TmdbId is null || movie.TmdbId == file.TmdbId)));

        return matches;

        void Assign(Func<ProfileFileMovie, Movie?> find)
        {
            for (var index = 0; index < fileMovies.Count; index++)
            {
                if (matches[index] is null && find(fileMovies[index]) is { } movie && taken.Add(movie.Id))
                {
                    matches[index] = movie.Id;
                }
            }
        }
    }

    private static IEnumerable<MovieTitleKey> Keys(string title, string? catalogId, int? releaseYear) =>
        new[] { title, CatalogTitles.English(catalogId) }
            .OfType<string>()
            .Select(value => MovieTitleKey.Create(value, releaseYear))
            .Distinct();
}
