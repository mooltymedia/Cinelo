using System.Net;
using Cinelo.Core.Configuration;
using Cinelo.Core.Tmdb;

namespace Cinelo.Tests.Tmdb;

public sealed class TmdbClientTests
{
    private const string ReadAccessToken = "eyJhbGciOiJIUzI1NiJ9.eyJhdWQiOiJ0ZXN0In0.signature";

    private const string JurassicParkJson = """
        {
          "adult": false,
          "id": 329,
          "title": "Jurassic Park",
          "original_title": "Jurassic Park",
          "release_date": "1993-06-11",
          "runtime": 127,
          "overview": "Un milliardaire ouvre un parc peuplé de dinosaures.",
          "poster_path": "/jurassic.jpg",
          "genres": [ { "id": 12, "name": "Aventure" }, { "id": 878, "name": "Science-Fiction" } ],
          "credits": {
            "crew": [
              { "name": "Steven Spielberg", "job": "Director" },
              { "name": "John Williams", "job": "Original Music Composer" }
            ]
          }
        }
        """;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetMovieAsync_MapsTheTmdbResponse()
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(JurassicParkJson));
        var client = CreateClient(handler, ReadAccessToken);

        var movie = await client.GetMovieAsync(329, CancellationToken);

        Assert.Equal(
            new TmdbMovieDetails(
                329,
                "Jurassic Park",
                "Jurassic Park",
                1993,
                127,
                "Aventure, Science-Fiction",
                "Steven Spielberg",
                "Un milliardaire ouvre un parc peuplé de dinosaures.",
                "/jurassic.jpg",
                false),
            movie);
    }

    [Theory]
    [InlineData("\"adult\": false,", "/jurassic.jpg", false)]
    [InlineData("\"adult\": true,", null, true)]
    [InlineData("\"adult\": null,", null, null)]
    [InlineData("", null, null)]
    public async Task GetMovieAsync_KeepsThePosterOnlyWhenTmdbSaysTheMovieIsNotForAdults(string adult, string? posterPath, bool? isAdult)
    {
        var json = JurassicParkJson.Replace("\"adult\": false,", adult, StringComparison.Ordinal);
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(json));

        var movie = await CreateClient(handler, ReadAccessToken).GetMovieAsync(329, CancellationToken);

        Assert.Equal(("Jurassic Park", posterPath, isAdult), (movie!.Title, movie.PosterPath, movie.IsAdult));
    }

    [Fact]
    public async Task GetMovieAsync_KeepsTheStoredChildrenGenresInAnyLanguage()
    {
        var json = JurassicParkJson
            .Replace("\"id\": 12, \"name\": \"Aventure\"", "\"id\": 16, \"name\": \"Animated\"", StringComparison.Ordinal)
            .Replace("\"id\": 878, \"name\": \"Science-Fiction\"", "\"id\": 10751, \"name\": \"Family\"", StringComparison.Ordinal);
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(json));

        var movie = await CreateClient(handler, ReadAccessToken).GetMovieAsync(329, CancellationToken);

        Assert.Equal("Animation, Familial", movie?.Genres);
    }

    [Fact]
    public async Task GetMovieAsync_WithReadAccessToken_SendsBearerHeaderAndFrenchLanguage()
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(JurassicParkJson));

        await CreateClient(handler, ReadAccessToken).GetMovieAsync(329, CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal(ReadAccessToken, request.Headers.Authorization?.Parameter);
        Assert.Equal(
            "https://api.themoviedb.org/3/movie/329?language=fr-FR&append_to_response=credits",
            request.RequestUri?.ToString());
    }

    [Theory]
    [InlineData("", "fr-FR")]
    [InlineData("fr", "fr-FR")]
    [InlineData("en", "en-US")]
    public async Task GetMovieAsync_AsksForTheLanguageOfTheApplication(string language, string expected)
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(JurassicParkJson));
        var settings = new CineloSettings { TmdbApiKey = ReadAccessToken, Language = language };

        await new TmdbClient(new FakeHttpClientFactory(handler), settings).GetMovieAsync(329, CancellationToken);

        Assert.Contains($"language={expected}&", Assert.Single(handler.Requests).RequestUri?.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetMovieAsync_WithApiKey_SendsItInTheQuery()
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(JurassicParkJson));

        await CreateClient(handler, "0123456789abcdef").GetMovieAsync(329, CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Null(request.Headers.Authorization);
        Assert.EndsWith("&api_key=0123456789abcdef", request.RequestUri?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetMovieAsync_WhenMovieDoesNotExist_ReturnsNull()
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await CreateClient(handler, ReadAccessToken).GetMovieAsync(1, CancellationToken));
    }

    [Fact]
    public async Task GetMovieAsync_WithMissingFields_KeepsThemEmpty()
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json("""
            { "id": 7, "title": "", "original_title": "Original", "release_date": "", "runtime": 0, "poster_path": null }
            """));

        var movie = await CreateClient(handler, ReadAccessToken).GetMovieAsync(7, CancellationToken);

        Assert.Equal(new TmdbMovieDetails(7, "Original", "Original", null, null, null, null, null, null, null), movie);
    }

    [Fact]
    public async Task GetMovieAsync_WithoutApiKey_Throws()
    {
        var client = CreateClient(new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json("{}")), string.Empty);

        Assert.False(client.IsConfigured);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetMovieAsync(329, CancellationToken));
    }

    [Fact]
    public async Task DownloadPosterAsync_UsesTheImageServerWithoutCredentials()
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });

        var bytes = await CreateClient(handler, ReadAccessToken).DownloadPosterAsync("/jurassic.jpg", CancellationToken);

        Assert.Equal([1, 2, 3], bytes);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://image.tmdb.org/t/p/w500/jurassic.jpg", request.RequestUri?.ToString());
        Assert.Null(request.Headers.Authorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    public async Task IsApiKeyValidAsync_ChecksTheKeyWithTmdb(HttpStatusCode statusCode, bool expected)
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(statusCode));
        var client = CreateClient(handler, string.Empty);

        Assert.Equal(expected, await client.IsApiKeyValidAsync(ReadAccessToken, CancellationToken));

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.themoviedb.org/3/authentication", request.RequestUri?.ToString());
        Assert.Equal(ReadAccessToken, request.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task IsApiKeyValidAsync_WithEmptyKey_ReturnsFalseWithoutCallingTmdb()
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));

        Assert.False(await CreateClient(handler, string.Empty).IsApiKeyValidAsync("  ", CancellationToken));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetMovieAsync_UsesTheCurrentKeyAfterSettingsChange()
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(JurassicParkJson));
        var settings = new CineloSettings();
        var client = new TmdbClient(new FakeHttpClientFactory(handler), settings);
        Assert.False(client.IsConfigured);

        settings.TmdbApiKey = ReadAccessToken;
        await client.GetMovieAsync(329, CancellationToken);

        Assert.True(client.IsConfigured);
        Assert.Equal(ReadAccessToken, Assert.Single(handler.Requests).Headers.Authorization?.Parameter);
    }

    [Theory]
    [InlineData(ReadAccessToken, true)]
    [InlineData("0123456789abcdef", false)]
    [InlineData("", false)]
    public void IsReadAccessToken_RecognizesTheTokenFormat(string apiKey, bool expected)
    {
        Assert.Equal(expected, TmdbClient.IsReadAccessToken(apiKey));
    }

    private static TmdbClient CreateClient(HttpMessageHandler handler, string apiKey) =>
        new(new FakeHttpClientFactory(handler), new CineloSettings { TmdbApiKey = apiKey });
}
