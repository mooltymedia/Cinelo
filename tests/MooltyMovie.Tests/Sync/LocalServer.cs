using System.Text;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MooltyMovie.Core.Sync;
using MooltyMovie.Server;

namespace MooltyMovie.Tests.Sync;

internal sealed class LocalServer : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mooltymovie-tests", $"serveur-{Guid.NewGuid():N}");
    private readonly List<HttpClient> _clients = [];
    private WebApplication? _app;

    public string Address { get; private set; } = string.Empty;

    public static async Task<LocalServer> StartAsync(params (string Key, string Value)[] settings)
    {
        var server = new LocalServer();
        await server.RestartAsync(settings);
        return server;
    }

    public async Task RestartAsync(params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?> { ["MooltyMovie:DataDirectory"] = _directory };
        foreach (var (key, value) in settings)
        {
            values[$"MooltyMovie:{key}"] = value;
        }

        _app = MooltyMovieServer.Create([], builder =>
        {
            builder.WebHost.UseUrls(Address.Length == 0 ? "http://127.0.0.1:0" : Address);
            builder.Logging.ClearProviders();
            builder.Configuration.AddInMemoryCollection(values);
        });

        await _app.StartAsync(TestContext.Current.CancellationToken);
        Address = _app.Urls.First();
    }

    public async Task StopAsync()
    {
        if (_app is not null)
        {
            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await _app.StopAsync(patience.Token);
            await _app.DisposeAsync();
            _app = null;
        }
    }

    public async Task<IReadOnlyList<string>> ReadInvitesAsync()
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(_directory, ServerStore.DatabaseFileName)}");
        return [.. await connection.QueryAsync<string>("SELECT code_hash FROM invites ORDER BY code_hash;")];
    }

    public async Task<string> ReadStoredBytesAsync()
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        var content = new StringBuilder();
        foreach (var file in Directory.GetFiles(_directory))
        {
            content.Append(Encoding.Latin1.GetString(await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken)));
        }

        return content.ToString();
    }

    public async Task LoseDataAsync()
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
        await RestartAsync();
    }

    public async Task<byte[]> SaveDataAsync()
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        var data = await File.ReadAllBytesAsync(Path.Combine(_directory, ServerStore.DatabaseFileName), TestContext.Current.CancellationToken);
        await RestartAsync();
        return data;
    }

    public async Task RestoreDataAsync(byte[] data)
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
        Directory.CreateDirectory(_directory);
        await File.WriteAllBytesAsync(Path.Combine(_directory, ServerStore.DatabaseFileName), data, TestContext.Current.CancellationToken);
        await RestartAsync();
    }

    public HttpClient CreateHttpClient()
    {
        var client = new HttpClient { BaseAddress = new Uri(Address), Timeout = TimeSpan.FromSeconds(60) };
        _clients.Add(client);
        return client;
    }

    public HttpSyncServer CreateClient() => new(CreateHttpClient());

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        await StopAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }
}
