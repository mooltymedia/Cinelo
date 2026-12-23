using Cinelo.Core.Data.Migrations;
using Microsoft.Data.Sqlite;

namespace Cinelo.Tests.Data;

public sealed class ExclusionReasonConstraintTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();

    public ExclusionReasonConstraintTests() =>
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task ExclusionReason_RejectsUnknownValues()
    {
        await _database.ExecuteAsync(
            "INSERT INTO movies (file_name, title, created_at, updated_at) VALUES ('a.mkv', 'A', '2026-12-20T00:00:00Z', '2026-12-20T00:00:00Z');");

        await _database.ExecuteAsync("INSERT INTO profile_movies (profile_id, movie_id, exclusion_reason, updated_at) VALUES (1, 1, 'not_seen', '2026-12-20T00:00:00Z');");
        await _database.ExecuteAsync("UPDATE profile_movies SET exclusion_reason = 'not_interested';");

        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync("UPDATE profile_movies SET exclusion_reason = 'bored';"));
    }
}

public sealed class SchemaConstraintTests : IDisposable
{
    private const string Now = "'2026-12-20T10:00:00Z'";

    private readonly TemporaryDatabase _database = new();

    public SchemaConstraintTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

        _database.ExecuteAsync($"""
            INSERT INTO movies (id, tmdb_id, file_name, title, created_at, updated_at)
            VALUES
                (1, 329, 'a.mkv', 'Jurassic Park', {Now}, {Now}),
                (2, 22, 'b.mkv', 'Pirates des Caraïbes', {Now}, {Now}),
                (3, 1555, 'c.avi', 'L''Auberge espagnole', {Now}, {Now});
            """).GetAwaiter().GetResult();
    }

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task ProfileMovies_HaveEloAndCountersByDefault()
    {
        await _database.ExecuteAsync($"INSERT INTO profile_movies (profile_id, movie_id, updated_at) VALUES (1, 1, {Now});");

        Assert.Equal(1500, await _database.ExecuteScalarAsync("SELECT elo_rating FROM profile_movies WHERE movie_id = 1;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT duel_count FROM profile_movies WHERE movie_id = 1;"));
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT is_present FROM movies WHERE id = 1;"));
    }

    [Fact]
    public async Task Movies_AllowSeveralMoviesWithoutTmdbId()
    {
        await _database.ExecuteAsync($"""
            INSERT INTO movies (file_name, title, created_at, updated_at)
            VALUES ('d.mkv', 'L''avare', {Now}, {Now}), ('e.mkv', 'Les 3 Petits Cochons', {Now}, {Now});
            """);

        Assert.Equal(2, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE tmdb_id IS NULL;"));
    }

    [Theory]
    [InlineData("INSERT INTO movies (tmdb_id, file_name, title, created_at, updated_at) VALUES (329, 'z.mkv', 'Doublon', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z');")]
    [InlineData("INSERT INTO movies (file_name, title, created_at, updated_at) VALUES ('a.mkv', 'Doublon', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z');")]
    [InlineData("UPDATE movies SET is_present = 2 WHERE id = 1;")]
    [InlineData("UPDATE movies SET release_year = 'mille neuf cent' WHERE id = 1;")]
    [InlineData("UPDATE movies SET for_children = 2 WHERE id = 1;")]
    [InlineData("UPDATE profiles SET kind = 'arthouse' WHERE id = 1;")]
    [InlineData("UPDATE profiles SET kind = 'other' WHERE id = 1;")]
    [InlineData("INSERT INTO profile_movies (profile_id, movie_id, duel_count, win_count, updated_at) VALUES (1, 1, 1, 2, '2026-12-20T10:00:00Z');")]
    [InlineData("INSERT INTO profile_movies (profile_id, movie_id, updated_at) VALUES (42, 1, '2026-12-20T10:00:00Z');")]
    [InlineData("INSERT INTO profiles (name, created_at, updated_at) VALUES ('moi', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z');")]
    public async Task Movies_RejectInvalidData(string sql)
    {
        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync(sql));
    }

    [Fact]
    public async Task Duels_AcceptWinnerOrSkippedDuel()
    {
        await _database.ExecuteAsync($"""
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES
                (1, 1, 2, 2, 1500, 1500, 1480, 1520, {Now}),
                (1, 1, 3, NULL, 1480, 1500, 1480, 1500, {Now});
            """);

        Assert.Equal(2, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels;"));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 2, 3)]
    [InlineData(1, 42, 1)]
    public async Task Duels_RejectInvalidMovies(int leftMovieId, int rightMovieId, int winnerMovieId)
    {
        var sql = $"""
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (1, {leftMovieId}, {rightMovieId}, {winnerMovieId}, 1500, 1500, 1516, 1484, {Now});
            """;

        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync(sql));
    }
}
