namespace Cinelo.Core.Tmdb;

public interface ITmdbClient
{
    bool IsConfigured { get; }

    Task<TmdbMovieDetails?> GetMovieAsync(int tmdbId, CancellationToken cancellationToken = default);

    Task<bool> IsApiKeyValidAsync(string apiKey, CancellationToken cancellationToken = default);

    Task<byte[]> DownloadPosterAsync(string posterPath, CancellationToken cancellationToken = default);
}
