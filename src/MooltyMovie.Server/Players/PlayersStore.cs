using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace MooltyMovie.Server.Players;

public enum SaveResult
{
    Saved,
    Refused,
    Withdrawn,
}

public sealed class PlayersStore
{
    public const string DatabaseFileName = "mooltymovie-players.db";

    private readonly string _connectionString;

    public PlayersStore(IOptions<PlayersOptions> options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.DataDirectory));
        Directory.CreateDirectory(directory);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(directory, DatabaseFileName) }.ToString();
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        connection.Execute(
            """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS players (
                id TEXT PRIMARY KEY,
                secret_hash TEXT NOT NULL,
                duel_count INTEGER NOT NULL DEFAULT 0,
                movies BLOB,
                withdrawn_at INTEGER,
                updated_at INTEGER NOT NULL
            ) STRICT;

            CREATE INDEX IF NOT EXISTS ix_players_updated_at ON players (updated_at);
            """);
    }

    public async Task<bool> ExistsAsync(string id, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM players WHERE id = @Id);", new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<SaveResult> SaveAsync(
        string id,
        string secretHash,
        IReadOnlyList<PlayerMovie> movies,
        long acceptedAt,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(movies);

        await using var connection = await OpenAsync(cancellationToken);

        var isSaved = await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO players (id, secret_hash, duel_count, movies, updated_at)
            VALUES (@Id, @SecretHash, @DuelCount, @Movies, @Now)
            ON CONFLICT (id) DO UPDATE
            SET duel_count = excluded.duel_count,
                movies = excluded.movies,
                withdrawn_at = NULL,
                updated_at = excluded.updated_at
            WHERE secret_hash = excluded.secret_hash AND (withdrawn_at IS NULL OR withdrawn_at < @AcceptedAt);
            """,
            new
            {
                Id = id,
                SecretHash = secretHash,
                DuelCount = movies.Sum(movie => (long)movie.Duels) / 2,
                Movies = JsonSerializer.SerializeToUtf8Bytes(movies, PlayersJsonContext.Default.IReadOnlyListPlayerMovie),
                AcceptedAt = acceptedAt,
                Now = now.ToUnixTimeSeconds(),
            },
            cancellationToken: cancellationToken)) > 0;
        if (isSaved)
        {
            return SaveResult.Saved;
        }

        var expected = await FindSecretHashAsync(connection, id, cancellationToken);
        return expected is not null && ServerSetup.AreSame(secretHash, expected) ? SaveResult.Withdrawn : SaveResult.Refused;
    }

    public async Task<bool> WithdrawAsync(string id, string secretHash, long withdrawnAt, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var expected = await FindSecretHashAsync(connection, id, cancellationToken);
        if (expected is null)
        {
            return true;
        }

        if (!ServerSetup.AreSame(secretHash, expected))
        {
            return false;
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            PRAGMA secure_delete = ON;
            UPDATE players
            SET duel_count = 0, movies = NULL, withdrawn_at = MAX(COALESCE(withdrawn_at, 0), @WithdrawnAt), updated_at = @Now
            WHERE id = @Id;
            """,
            new { Id = id, WithdrawnAt = withdrawnAt, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));
        return true;
    }

    public async Task DeleteOldAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM players WHERE updated_at < @Before;",
            new { Before = before.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));
    }

    public async Task<PlayersRanking> ComputeAsync(int minPlayerDuels, int minMoviePlayers, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var calculator = new RankingCalculator();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT movies FROM players WHERE duel_count >= $minimum AND movies IS NOT NULL;";
        command.Parameters.AddWithValue("$minimum", minPlayerDuels);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            calculator.Add(JsonSerializer.Deserialize(reader.GetFieldValue<byte[]>(0), PlayersJsonContext.Default.IReadOnlyListPlayerMovie)!);
        }

        return calculator.Build(minMoviePlayers, now);
    }

    private static Task<string?> FindSecretHashAsync(SqliteConnection connection, string id, CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT secret_hash FROM players WHERE id = @Id;", new { Id = id }, cancellationToken: cancellationToken));

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
