using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Cinelo.Core.Configuration;
using Cinelo.Core.Localization;
using Cinelo.Core.Movies;

namespace Cinelo.Core.Tmdb;

public sealed class TmdbClient : ITmdbClient
{
    public static readonly Uri ApiBaseAddress = new("https://api.themoviedb.org/3/");

    public static readonly Uri ImageBaseAddress = new("https://image.tmdb.org/t/p/w500/");

    public const string ApiKeyPageUrl = "https://www.themoviedb.org/settings/api";

    public const string HttpClientName = "Tmdb";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly CineloSettings _settings;

    public TmdbClient(IHttpClientFactory httpClientFactory, CineloSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _httpClientFactory = httpClientFactory;
        _settings = settings;
    }

    public bool IsConfigured => ApiKey.Length > 0;

    private string ApiKey => _settings.TmdbApiKey?.Trim() ?? string.Empty;

    private string Language => AppLanguages.FromCode(_settings.Language).CultureName;

    public async Task<TmdbMovieDetails?> GetMovieAsync(int tmdbId, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        var path = $"movie/{tmdbId.ToString(CultureInfo.InvariantCulture)}?language={Uri.EscapeDataString(Language)}&append_to_response=credits";
        using var request = CreateApiRequest(path, ApiKey);
        using var response = await CreateHttpClient().SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        var movie = await response.Content.ReadFromJsonAsync(TmdbJsonContext.Default.TmdbMovieResponse, cancellationToken)
            ?? throw new InvalidDataException($"TMDB returned an empty response for movie {tmdbId}.");

        return ToDetails(movie);
    }

    public async Task<bool> IsApiKeyValidAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        var trimmedApiKey = apiKey?.Trim() ?? string.Empty;
        if (trimmedApiKey.Length == 0)
        {
            return false;
        }

        using var request = CreateApiRequest("authentication", trimmedApiKey);
        using var response = await CreateHttpClient().SendAsync(request, cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task<byte[]> DownloadPosterAsync(string posterPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(posterPath);

        var posterUri = new Uri(ImageBaseAddress, posterPath.TrimStart('/'));
        using var response = await CreateHttpClient().GetAsync(posterUri, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    internal static bool IsReadAccessToken(string apiKey) =>
        apiKey.StartsWith("eyJ", StringComparison.Ordinal) && apiKey.Contains('.', StringComparison.Ordinal);

    private static TmdbMovieDetails ToDetails(TmdbMovieResponse movie)
    {
        int? releaseYear = movie.ReleaseDate is { Length: >= 4 } releaseDate
            && int.TryParse(releaseDate.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            ? year
            : null;

        var genres = movie.Genres is { Count: > 0 }
            ? string.Join(", ", movie.Genres.Select(genre => ChildrenMovies.StoredGenreName(genre.Id, genre.Name)))
            : null;

        var directors = movie.Credits?.Crew?
            .Where(member => string.Equals(member.Job, "Director", StringComparison.Ordinal))
            .Select(member => member.Name)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new TmdbMovieDetails(
            movie.Id,
            string.IsNullOrWhiteSpace(movie.Title) ? movie.OriginalTitle ?? string.Empty : movie.Title,
            NullIfEmpty(movie.OriginalTitle),
            releaseYear,
            movie.Runtime is > 0 ? movie.Runtime : null,
            genres,
            directors is { Count: > 0 } ? string.Join(", ", directors) : null,
            NullIfEmpty(movie.Overview),
            movie.Adult == false ? NullIfEmpty(movie.PosterPath) : null,
            movie.Adult);
    }

    private static HttpRequestMessage CreateApiRequest(string pathAndQuery, string apiKey)
    {
        if (!IsReadAccessToken(apiKey))
        {
            var separator = pathAndQuery.Contains('?', StringComparison.Ordinal) ? '&' : '?';
            pathAndQuery += $"{separator}api_key={Uri.EscapeDataString(apiKey)}";
        }

        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(ApiBaseAddress, pathAndQuery));
        if (IsReadAccessToken(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        return request;
    }

    private HttpClient CreateHttpClient() => _httpClientFactory.CreateClient(HttpClientName);

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("The TMDB API key is not configured.");
        }
    }
}
