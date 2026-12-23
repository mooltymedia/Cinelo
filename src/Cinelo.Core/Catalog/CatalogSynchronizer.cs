using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;

namespace Cinelo.Core.Catalog;

public sealed class CatalogSynchronizer(
    IMovieRepository movieRepository,
    IProfileRepository profileRepository,
    TimeProvider timeProvider) : ICatalogSynchronizer
{
    public async Task<bool> SynchronizeAsync(CancellationToken cancellationToken = default)
    {
        var profiles = await profileRepository.GetAllAsync(cancellationToken);
        var isUsed = profiles.Any(profile => profile.Source != ProfileSource.Library);
        var movies = await movieRepository.GetAllAsync(cancellationToken);

        if (!isUsed && !movies.Any(movie => movie.IsInCatalog))
        {
            return false;
        }

        var catalog = isUsed ? await Task.Run(MovieCatalog.LoadEmbedded, cancellationToken) : [];
        await movieRepository.SaveCatalogChangesAsync(Compare(movies, catalog, timeProvider.GetUtcNow()), cancellationToken);
        return isUsed;
    }

    internal static CatalogChanges Compare(
        IReadOnlyList<Movie> movies,
        IReadOnlyList<CatalogMovie> catalog,
        DateTimeOffset timestamp)
    {
        var moviesByCatalogId = movies
            .Where(movie => movie.CatalogId is not null)
            .ToDictionary(movie => movie.CatalogId!, StringComparer.Ordinal);
        var moviesByTmdbId = movies
            .Where(movie => movie.TmdbId is not null)
            .ToDictionary(movie => movie.TmdbId!.Value);
        var untaggedMovies = movies
            .Where(movie => movie is { TmdbId: null, CatalogId: null })
            .ToLookup(movie => MovieTitleKey.Create(movie.Title, movie.ReleaseYear));

        var added = new List<CatalogMovie>();
        var linked = new List<CatalogMovieLink>();
        var matchedMovieIds = new HashSet<long>();

        foreach (var entry in catalog)
        {
            var movie = moviesByCatalogId.GetValueOrDefault(entry.Id)
                ?? (entry.TmdbId is { } tmdbId ? moviesByTmdbId.GetValueOrDefault(tmdbId) : null)
                ?? untaggedMovies[MovieTitleKey.Create(entry.Title, entry.ReleaseYear)].FirstOrDefault()
                ?? (entry.EnglishTitle is { } englishTitle
                    ? untaggedMovies[MovieTitleKey.Create(englishTitle, entry.ReleaseYear)].FirstOrDefault()
                    : null);

            if (movie is null || !matchedMovieIds.Add(movie.Id))
            {
                added.Add(entry);
            }
            else if (!IsUpToDate(movie, entry))
            {
                linked.Add(new CatalogMovieLink(movie.Id, entry));
            }
        }

        var removedMovieIds = movies
            .Where(movie => movie.IsInCatalog && !matchedMovieIds.Contains(movie.Id))
            .Select(movie => movie.Id)
            .ToList();

        return new CatalogChanges(added, linked, removedMovieIds, timestamp);
    }

    private static bool IsUpToDate(Movie movie, CatalogMovie entry) =>
        movie.IsInCatalog
        && movie.CatalogId == entry.Id
        && movie.CatalogThemes == entry.ThemesText
        && (movie.FileName is not null
            || (movie.TmdbId == entry.TmdbId
                && movie.Title == entry.Title
                && movie.OriginalTitle == entry.OriginalTitle
                && movie.ReleaseYear == entry.ReleaseYear
                && movie.RuntimeMinutes == entry.RuntimeMinutes
                && movie.Director == entry.Director));
}
