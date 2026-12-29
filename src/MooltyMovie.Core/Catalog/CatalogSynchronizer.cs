using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Catalog;

public sealed class CatalogSynchronizer(IMovieRepository movieRepository, TimeProvider timeProvider) : ICatalogSynchronizer
{
    public async Task SynchronizeAsync(CancellationToken cancellationToken = default)
    {
        var movies = await movieRepository.GetAllAsync(cancellationToken);
        var catalog = await Task.Run(MovieCatalog.LoadEmbedded, cancellationToken);
        await movieRepository.SaveCatalogChangesAsync(Compare(movies, catalog, timeProvider.GetUtcNow()), cancellationToken);
    }

    internal static CatalogChanges Compare(IReadOnlyList<Movie> movies, IReadOnlyList<CatalogMovie> catalog, DateTimeOffset timestamp)
    {
        var moviesById = movies.ToDictionary(movie => movie.CatalogId, StringComparer.Ordinal);
        var catalogIds = catalog.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);

        return new CatalogChanges(
            [.. catalog.Where(entry => !moviesById.TryGetValue(entry.Id, out var movie) || !IsUpToDate(movie, entry))],
            [.. movies.Where(movie => movie.IsInCatalog && !catalogIds.Contains(movie.CatalogId)).Select(movie => movie.Id)],
            timestamp);
    }

    private static bool IsUpToDate(Movie movie, CatalogMovie entry) =>
        movie.IsInCatalog
        && movie.Title == entry.Title
        && movie.OriginalTitle == entry.OriginalTitle
        && movie.ReleaseYear == entry.ReleaseYear
        && movie.RuntimeMinutes == entry.RuntimeMinutes
        && movie.Director == entry.Director
        && movie.Region == entry.Region;
}
