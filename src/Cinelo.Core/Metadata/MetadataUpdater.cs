using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;
using Cinelo.Core.Tmdb;
using Microsoft.Extensions.Logging;

namespace Cinelo.Core.Metadata;

public sealed partial class MetadataUpdater(
    IMovieRepository movieRepository,
    ITmdbClient tmdbClient,
    CineloSettings settings,
    CineloPaths paths,
    TimeProvider timeProvider,
    ILogger<MetadataUpdater> logger) : IMetadataUpdater
{
    private const int MaxDegreeOfParallelism = 4;

    private static readonly string[] LocalPosterExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public async Task<MetadataUpdateResult> UpdateAsync(
        IProgress<MetadataProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var movies = (await movieRepository.GetAllAsync(cancellationToken))
            .Where(movie => movie.IsPresent && (NeedsMetadata(movie) || !PosterExists(movie)))
            .ToList();

        var counters = new Counters();
        var processed = 0;
        progress?.Report(new MetadataProgress(0, movies.Count));

        Directory.CreateDirectory(paths.PostersDirectory);

        await Parallel.ForEachAsync(
            movies,
            new ParallelOptions { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = cancellationToken },
            async (movie, token) =>
            {
                await ProcessMovieAsync(movie, counters, token);
                progress?.Report(new MetadataProgress(Interlocked.Increment(ref processed), movies.Count));
            });

        return new MetadataUpdateResult(
            tmdbClient.IsConfigured,
            counters.MetadataUpdated,
            counters.PostersSaved,
            counters.NotFound,
            counters.Failed,
            counters.WithoutPoster);
    }

    private bool NeedsMetadata(Movie movie) =>
        tmdbClient.IsConfigured && movie.TmdbId is not null && movie.MetadataUpdatedAt is null;

    private bool PosterExists(Movie movie) =>
        movie.PosterFileName is not null && File.Exists(Path.Combine(paths.PostersDirectory, movie.PosterFileName));

    private async Task ProcessMovieAsync(Movie movie, Counters counters, CancellationToken cancellationToken)
    {
        var tmdbPosterPath = movie.TmdbPosterPath;

        try
        {
            if (NeedsMetadata(movie))
            {
                var details = await tmdbClient.GetMovieAsync(movie.TmdbId!.Value, cancellationToken);

                if (details is null)
                {
                    Interlocked.Increment(ref counters.NotFound);
                    LogMovieNotFound(movie.TmdbId.Value, movie.FileName);
                }
                else
                {
                    await movieRepository.SaveMetadataAsync(movie.Id, details, timeProvider.GetUtcNow(), cancellationToken);
                    Interlocked.Increment(ref counters.MetadataUpdated);
                    tmdbPosterPath = details.PosterPath;
                }
            }

            if (PosterExists(movie))
            {
                return;
            }

            var posterFileName = await SavePosterAsync(movie, tmdbPosterPath, cancellationToken);

            if (posterFileName is null)
            {
                Interlocked.Increment(ref counters.WithoutPoster);
                return;
            }

            await movieRepository.SavePosterFileNameAsync(movie.Id, posterFileName, timeProvider.GetUtcNow(), cancellationToken);
            Interlocked.Increment(ref counters.PostersSaved);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            Interlocked.Increment(ref counters.Failed);
            LogMovieFailed(exception, movie.FileName);
        }
    }

    private async Task<string?> SavePosterAsync(Movie movie, string? tmdbPosterPath, CancellationToken cancellationToken)
    {
        if (tmdbPosterPath is not null && movie.TmdbId is { } tmdbId)
        {
            var extension = Path.GetExtension(tmdbPosterPath);
            var fileName = $"{tmdbId}{(string.IsNullOrEmpty(extension) ? ".jpg" : extension)}";
            var bytes = await tmdbClient.DownloadPosterAsync(tmdbPosterPath, cancellationToken);
            await WriteAtomicallyAsync(Path.Combine(paths.PostersDirectory, fileName), bytes, cancellationToken);
            return fileName;
        }

        var localPosterPath = FindLocalPoster(movie.FileName);
        if (localPosterPath is null)
        {
            return null;
        }

        var localFileName = $"local-{movie.Id}{Path.GetExtension(localPosterPath).ToLowerInvariant()}";
        var localBytes = await File.ReadAllBytesAsync(localPosterPath, cancellationToken);
        await WriteAtomicallyAsync(Path.Combine(paths.PostersDirectory, localFileName), localBytes, cancellationToken);
        return localFileName;
    }

    private string? FindLocalPoster(string movieFileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(movieFileName);

        return LocalPosterExtensions
            .Select(extension => Path.Combine(settings.MoviesDirectory, $"{baseName}-poster{extension}"))
            .FirstOrDefault(File.Exists);
    }

    private static async Task WriteAtomicallyAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await File.WriteAllBytesAsync(temporaryPath, bytes, cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "TMDb movie {TmdbId} was not found ({FileName}).")]
    private partial void LogMovieNotFound(int tmdbId, string fileName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Metadata update failed for {FileName}.")]
    private partial void LogMovieFailed(Exception exception, string fileName);

    private sealed class Counters
    {
        public int MetadataUpdated;
        public int PostersSaved;
        public int NotFound;
        public int Failed;
        public int WithoutPoster;
    }
}
