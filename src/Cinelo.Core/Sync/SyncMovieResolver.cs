using Cinelo.Core.Catalog;
using Cinelo.Core.Exchange;
using Cinelo.Core.Movies;

namespace Cinelo.Core.Sync;

internal sealed class SyncMovieRow
{
    public long Id { get; init; }

    public required string SyncId { get; init; }

    public string? CatalogId { get; init; }

    public int? TmdbId { get; init; }

    public required string Title { get; init; }

    public int? ReleaseYear { get; init; }

    public bool? ForChildren { get; set; }

    public DateTimeOffset? ForChildrenUpdatedAt { get; set; }

    public string? FileName { get; set; }

    public bool IsPresent { get; set; }

    public bool? InLibrary { get; set; }

    public DateTimeOffset? InLibraryUpdatedAt { get; set; }

    public bool IsInFolder => IsPresent && FileName is not null && !ImportedMovieIds.IsImported(FileName);
}

internal sealed class SyncMovieResolver
{
    private readonly Dictionary<string, SyncMovieRow> _bySyncId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SyncMovieRow> _byCatalogId = new(StringComparer.Ordinal);
    private readonly Dictionary<int, SyncMovieRow> _byTmdbId = [];
    private readonly Dictionary<MovieTitleKey, List<SyncMovieRow>> _byTitle = [];

    public SyncMovieResolver(IEnumerable<SyncMovieRow> movies, IEnumerable<(string SyncId, long MovieId)> aliases)
    {
        var byId = new Dictionary<long, SyncMovieRow>();
        foreach (var movie in movies)
        {
            byId.Add(movie.Id, movie);
            Add(movie);
        }

        foreach (var (syncId, movieId) in aliases)
        {
            _bySyncId[syncId] = byId[movieId];
        }
    }

    public SyncMovieRow? Find(string? syncId) => syncId is null ? null : _bySyncId.GetValueOrDefault(syncId);

    public SyncMovieRow? Match(SyncRecord record)
    {
        if (record.CatalogId is { } catalogId && _byCatalogId.TryGetValue(catalogId, out var movie))
        {
            return movie;
        }

        if (record.TmdbId is { } tmdbId && _byTmdbId.TryGetValue(tmdbId, out movie))
        {
            return movie;
        }

        return Keys(record.Title!, record.CatalogId, record.ReleaseYear)
            .SelectMany(key => _byTitle.GetValueOrDefault(key) ?? [])
            .FirstOrDefault(candidate => candidate.TmdbId is null || record.TmdbId is null || candidate.TmdbId == record.TmdbId);
    }

    public void Add(SyncMovieRow movie)
    {
        _bySyncId[movie.SyncId] = movie;
        if (movie.CatalogId is { } catalogId && !ImportedMovieIds.IsImported(catalogId))
        {
            _byCatalogId[catalogId] = movie;
        }

        if (movie.TmdbId is { } tmdbId)
        {
            _byTmdbId[tmdbId] = movie;
        }

        foreach (var key in Keys(movie.Title, movie.CatalogId, movie.ReleaseYear))
        {
            if (!_byTitle.TryGetValue(key, out var movies))
            {
                _byTitle[key] = movies = [];
            }

            movies.Add(movie);
        }
    }

    public void AddAlias(string syncId, SyncMovieRow movie) => _bySyncId[syncId] = movie;

    private static IEnumerable<MovieTitleKey> Keys(string title, string? catalogId, int? releaseYear) =>
        new[] { title, CatalogTitles.English(catalogId) }
            .OfType<string>()
            .Select(value => MovieTitleKey.Create(value, releaseYear))
            .Distinct();
}
