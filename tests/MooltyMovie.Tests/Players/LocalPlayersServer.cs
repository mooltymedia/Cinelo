using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MooltyMovie.Server.Players;

namespace MooltyMovie.Tests.Players;

internal sealed class LocalPlayersServer : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mooltymovie-tests", $"joueurs-{Guid.NewGuid():N}");
    private readonly WebApplication _app;

    private LocalPlayersServer((string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?> { ["MooltyMovie:DataDirectory"] = _directory };
        foreach (var (key, value) in settings)
        {
            values[$"MooltyMovie:{key}"] = value;
        }

        _app = PlayersServer.Create([], builder =>
        {
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Configuration.AddInMemoryCollection(values);
            builder.Services.AddSingleton<TimeProvider>(Time);
        });
    }

    public MutableTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));

    public HttpClient Client { get; } = new();

    public long Now => Time.GetUtcNow().ToUnixTimeSeconds();

    public static async Task<LocalPlayersServer> StartAsync(params (string Key, string Value)[] settings)
    {
        var server = new LocalPlayersServer(settings);
        await server._app.StartAsync(TestContext.Current.CancellationToken);
        server.Client.BaseAddress = new Uri(server._app.Urls.First());
        return server;
    }

    public Task PublishAsync() =>
        _app.Services.GetRequiredService<RankingPublisher>().PublishAsync(TestContext.Current.CancellationToken);

    public async Task<PlayersRanking> ReadRankingAsync()
    {
        await PublishAsync();
        return (await Client.GetFromJsonAsync<PlayersRanking>("v1/ranking", TestContext.Current.CancellationToken))!;
    }

    public Task<HttpResponseMessage> SaveAsync(string id, string? secret, long acceptedAt, params PlayerMovie[] movies) =>
        SendAsync(HttpMethod.Put, $"v1/players/{id}", secret, new PlayerScoresRequest(acceptedAt, movies));

    public Task<HttpResponseMessage> WithdrawAsync(string id, string? secret, long at) =>
        SendAsync(HttpMethod.Delete, $"v1/players/{id}?at={at}", secret, null);

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync(CancellationToken.None);
        await _app.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? secret, PlayerScoresRequest? body)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative))
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        if (secret is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        }

        return await Client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
