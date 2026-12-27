using Cinelo.Core.Catalog;
using Cinelo.Core.Exchange;
using Cinelo.Core.Movies;

namespace Cinelo.Core.Library;

public sealed class LibrarySynchronizer(IMovieRepository movieRepository, TimeProvider timeProvider) : ILibrarySynchronizer
{
    public async Task<LibrarySynchronizationResult> SynchronizeAsync(
        string moviesDirectory,
        CancellationToken cancellationToken = default)
    {
        var existingMovies = await movieRepository.GetAllAsync(cancellationToken);
        var presentCount = existingMovies.Count(movie => movie.IsPresent);

        var scan = await Task.Run(() => ScanDirectory(moviesDirectory), cancellationToken);

        if (scan is null || (scan.Files.Count == 0 && presentCount > 0))
        {
            return LibrarySynchronizationResult.Unavailable(presentCount);
        }

        var moviesByTmdbId = existingMovies
            .Where(movie => movie.TmdbId is not null)
            .ToDictionary(movie => movie.TmdbId!.Value);
        var moviesByFileName = existingMovies
            .Where(movie => movie.FileName is not null)
            .ToDictionary(movie => movie.FileName!, StringComparer.OrdinalIgnoreCase);
        var catalogMovies = existingMovies
            .Where(movie => movie.FileName is null || ImportedMovieIds.IsImported(movie.FileName))
            .SelectMany(movie => new[] { movie.Title, CatalogTitles.English(movie.CatalogId) }
                .OfType<string>()
                .Select(title => (Key: MovieTitleKey.Create(title, movie.ReleaseYear), Movie: movie)))
            .ToLookup(entry => entry.Key, entry => entry.Movie);

        var addedFiles = new List<MovieFile>();
        var updatedFiles = new List<MovieFileUpdate>();
        var matchedMovieIds = new HashSet<long>();
        var returnedCount = 0;
        var linkedCount = 0;

        foreach (var file in scan.Files)
        {
            var movie = FindMovie(file, moviesByTmdbId, moviesByFileName, catalogMovies);

            if (movie is null || !matchedMovieIds.Add(movie.Id))
            {
                addedFiles.Add(file);
                continue;
            }

            var updateTitleAndYear = movie.MetadataUpdatedAt is null;
            var hasChanged =
                !string.Equals(movie.FileName, file.FileName, StringComparison.Ordinal)
                || !movie.IsPresent
                || (updateTitleAndYear && (movie.Title != file.Title || movie.ReleaseYear != file.ReleaseYear));

            if (!hasChanged)
            {
                continue;
            }

            if (movie.FileName is null || ImportedMovieIds.IsImported(movie.FileName))
            {
                linkedCount++;
            }
            else if (!movie.IsPresent)
            {
                returnedCount++;
            }

            updatedFiles.Add(new MovieFileUpdate(movie.Id, file, updateTitleAndYear));
        }

        var missingMovieIds = existingMovies
            .Where(movie => movie.IsPresent && !matchedMovieIds.Contains(movie.Id))
            .Select(movie => movie.Id)
            .ToList();

        var changes = new MovieLibraryChanges(addedFiles, updatedFiles, missingMovieIds, timeProvider.GetUtcNow());
        await movieRepository.SaveLibraryChangesAsync(changes, cancellationToken);

        return new LibrarySynchronizationResult(
            IsDirectoryAvailable: true,
            PresentCount: scan.Files.Count,
            AddedCount: addedFiles.Count + linkedCount,
            UpdatedCount: updatedFiles.Count - returnedCount - linkedCount,
            ReturnedCount: returnedCount,
            MissingCount: missingMovieIds.Count,
            IgnoredDuplicateFiles: scan.IgnoredDuplicateFiles);
    }

    private static Movie? FindMovie(
        MovieFile file,
        Dictionary<int, Movie> moviesByTmdbId,
        Dictionary<string, Movie> moviesByFileName,
        ILookup<MovieTitleKey, Movie> catalogMovies)
    {
        if (file.TmdbId is { } tmdbId)
        {
            return moviesByTmdbId.GetValueOrDefault(tmdbId)
                ?? (moviesByFileName.GetValueOrDefault(file.FileName) is { TmdbId: null } movieWithoutTmdbId
                    ? movieWithoutTmdbId
                    : null);
        }

        if (moviesByFileName.GetValueOrDefault(file.FileName) is { } movie)
        {
            return movie.TmdbId is null || movie.CatalogId is not null ? movie : null;
        }

        return catalogMovies[MovieTitleKey.Create(file.Title, file.ReleaseYear)].FirstOrDefault();
    }

    private static DirectoryScan? ScanDirectory(string moviesDirectory)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(moviesDirectory) || !Directory.Exists(moviesDirectory))
            {
                return null;
            }

            var files = new List<MovieFile>();
            var ignoredDuplicateFiles = new List<string>();
            var seenTmdbIds = new HashSet<int>();

            var fileNames = Directory
                .EnumerateFiles(moviesDirectory, "*", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .OfType<string>()
                .Order(StringComparer.OrdinalIgnoreCase);

            foreach (var fileName in fileNames)
            {
                if (!MovieFileNameParser.TryParse(fileName, out var file))
                {
                    continue;
                }

                if (file.TmdbId is { } tmdbId && !seenTmdbIds.Add(tmdbId))
                {
                    ignoredDuplicateFiles.Add(fileName);
                    continue;
                }

                files.Add(file);
            }

            return new DirectoryScan(files, ignoredDuplicateFiles);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed record DirectoryScan(IReadOnlyList<MovieFile> Files, IReadOnlyList<string> IgnoredDuplicateFiles);
}
