using Cinelo.Core.Configuration;
using Cinelo.Core.Localization;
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
    public static readonly TimeSpan RefreshAge = TimeSpan.FromDays(150);

    private const int MaxDegreeOfParallelism = 4;
    private const int MaxFailures = 5;
    private const string LocalPosterPrefix = "local-";

    private static readonly string[] LocalPosterExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    private string Language => AppLanguages.FromCode(settings.Language).Code;

    public async Task<MetadataUpdateResult> UpdateAsync(
        IProgress<MetadataProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var movies = (await movieRepository.GetAllAsync(cancellationToken))
            .Where(movie => movie.IsPresent
                ? NeedsMetadata(movie) || !PosterExists(movie)
                : NeedsOfficialPoster(movie))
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

    public async Task<int> RefreshExpiredAsync(
        IProgress<MetadataProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!tmdbClient.IsConfigured)
        {
            return 0;
        }

        var limit = timeProvider.GetUtcNow() - RefreshAge;
        var movies = (await movieRepository.GetAllAsync(cancellationToken))
            .Where(movie => IsExpired(movie, limit))
            .ToList();

        if (movies.Count == 0)
        {
            return 0;
        }

        var processed = 0;
        var refreshed = 0;
        var failed = 0;
        progress?.Report(new MetadataProgress(0, movies.Count));

        await Parallel.ForEachAsync(
            movies,
            new ParallelOptions { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = cancellationToken },
            async (movie, token) =>
            {
                if (Volatile.Read(ref failed) >= MaxFailures)
                {
                    return;
                }

                try
                {
                    if (await RefreshMovieAsync(movie, token))
                    {
                        Interlocked.Increment(ref refreshed);
                    }
                }
                catch (Exception exception) when (IsRecoverable(exception, token))
                {
                    Interlocked.Increment(ref failed);
                    LogMovieFailed(exception, movie.Title);
                }

                progress?.Report(new MetadataProgress(Interlocked.Increment(ref processed), movies.Count));
            });

        return refreshed;
    }

    private bool IsExpired(Movie movie, DateTimeOffset limit) =>
        movie.TmdbId is not null
        && (movie.MetadataUpdatedAt < limit
            || IsInAnotherLanguage(movie)
            || (UsesOfficialPoster(movie) && PosterExists(movie) && File.GetLastWriteTimeUtc(GetPosterPath(movie)) < limit.UtcDateTime));

    private bool IsInAnotherLanguage(Movie movie) =>
        AppLanguages.FromCode(movie.TmdbLanguage).Code != Language
        && (movie.MetadataUpdatedAt is not null || (UsesOfficialPoster(movie) && PosterExists(movie)));

    private bool UsesOfficialPoster(Movie movie) =>
        movie.PosterFileName?.StartsWith(LocalPosterPrefix, StringComparison.Ordinal) != true
        && (movie.MetadataUpdatedAt is not null || (settings.OfficialPosters && movie.IsInCatalog));

    private async Task<bool> RefreshMovieAsync(Movie movie, CancellationToken cancellationToken)
    {
        var details = await tmdbClient.GetMovieAsync(movie.TmdbId!.Value, cancellationToken);
        if (details is null)
        {
            LogMovieNotFound(movie.TmdbId.Value, movie.Title);
            return false;
        }

        if (UsesOfficialPoster(movie))
        {
            if (details.PosterPath is not null)
            {
                var posterFileName = await SavePosterAsync(movie, details.PosterPath, cancellationToken);
                if (posterFileName is not null && posterFileName != movie.PosterFileName)
                {
                    await movieRepository.SavePosterFileNameAsync(movie.Id, posterFileName, timeProvider.GetUtcNow(), cancellationToken);
                }
            }
            else if (PosterExists(movie))
            {
                File.SetLastWriteTimeUtc(GetPosterPath(movie), timeProvider.GetUtcNow().UtcDateTime);
            }
        }

        if (movie.MetadataUpdatedAt is not null)
        {
            await movieRepository.SaveMetadataAsync(movie.Id, details, timeProvider.GetUtcNow(), cancellationToken);
        }

        await movieRepository.SaveTmdbLanguageAsync(movie.Id, Language, cancellationToken);
        return true;
    }

    private static bool IsRecoverable(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or IOException or UnauthorizedAccessException or InvalidDataException or TaskCanceledException
        && !cancellationToken.IsCancellationRequested;

    private bool NeedsMetadata(Movie movie) =>
        tmdbClient.IsConfigured && movie.TmdbId is not null && movie.MetadataUpdatedAt is null;

    private bool NeedsOfficialPoster(Movie movie) =>
        settings.OfficialPosters && tmdbClient.IsConfigured && movie is { IsInCatalog: true, TmdbId: not null } && !PosterExists(movie);

    private bool PosterExists(Movie movie) =>
        movie.PosterFileName is not null && File.Exists(GetPosterPath(movie));

    private string GetPosterPath(Movie movie) => Path.Combine(paths.PostersDirectory, movie.PosterFileName!);

    private async Task ProcessMovieAsync(Movie movie, Counters counters, CancellationToken cancellationToken)
    {
        var tmdbPosterPath = movie.TmdbPosterPath;
        var needsTmdb = !movie.IsPresent || NeedsMetadata(movie) || (tmdbPosterPath is not null && movie.TmdbId is not null);
        if (needsTmdb && Volatile.Read(ref counters.ConsecutiveFailures) >= MaxFailures)
        {
            Interlocked.Increment(ref counters.Failed);
            return;
        }

        try
        {
            if (!movie.IsPresent)
            {
                var details = await tmdbClient.GetMovieAsync(movie.TmdbId!.Value, cancellationToken);
                if (details is null)
                {
                    Volatile.Write(ref counters.ConsecutiveFailures, 0);
                    Interlocked.Increment(ref counters.NotFound);
                    LogMovieNotFound(movie.TmdbId.Value, movie.Title);
                    return;
                }

                await movieRepository.SaveTmdbLanguageAsync(movie.Id, Language, cancellationToken);
                tmdbPosterPath = details.PosterPath;
            }
            else if (NeedsMetadata(movie))
            {
                var details = await tmdbClient.GetMovieAsync(movie.TmdbId!.Value, cancellationToken);

                if (details is null)
                {
                    Volatile.Write(ref counters.ConsecutiveFailures, 0);
                    Interlocked.Increment(ref counters.NotFound);
                    LogMovieNotFound(movie.TmdbId.Value, movie.Title);
                }
                else
                {
                    await movieRepository.SaveMetadataAsync(movie.Id, details, timeProvider.GetUtcNow(), cancellationToken);
                    await movieRepository.SaveTmdbLanguageAsync(movie.Id, Language, cancellationToken);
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
            if (needsTmdb)
            {
                Volatile.Write(ref counters.ConsecutiveFailures, 0);
            }
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            Interlocked.Increment(ref counters.Failed);
            Interlocked.Increment(ref counters.ConsecutiveFailures);
            LogMovieFailed(exception, movie.Title);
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

        var localFileName = $"{LocalPosterPrefix}{movie.Id}{Path.GetExtension(localPosterPath).ToLowerInvariant()}";
        var localBytes = await File.ReadAllBytesAsync(localPosterPath, cancellationToken);
        await WriteAtomicallyAsync(Path.Combine(paths.PostersDirectory, localFileName), localBytes, cancellationToken);
        return localFileName;
    }

    private string? FindLocalPoster(string? movieFileName)
    {
        if (movieFileName is null || string.IsNullOrWhiteSpace(settings.MoviesDirectory))
        {
            return null;
        }

        var baseName = Path.GetFileNameWithoutExtension(movieFileName);

        return LocalPosterExtensions
            .Select(extension => Path.Combine(settings.MoviesDirectory, $"{baseName}-poster{extension}"))
            .FirstOrDefault(File.Exists);
    }

    private async Task WriteAtomicallyAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            await File.WriteAllBytesAsync(temporaryPath, bytes, cancellationToken);
            File.SetLastWriteTimeUtc(temporaryPath, timeProvider.GetUtcNow().UtcDateTime);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "TMDb movie {TmdbId} was not found ({Title}).")]
    private partial void LogMovieNotFound(int tmdbId, string title);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Metadata update failed for {Title}.")]
    private partial void LogMovieFailed(Exception exception, string title);

    private sealed class Counters
    {
        public int MetadataUpdated;
        public int PostersSaved;
        public int NotFound;
        public int Failed;
        public int ConsecutiveFailures;
        public int WithoutPoster;
    }
}
