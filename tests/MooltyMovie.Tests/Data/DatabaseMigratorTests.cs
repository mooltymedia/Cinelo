using Microsoft.Data.Sqlite;
using MooltyMovie.Core.Data.Migrations;

namespace MooltyMovie.Tests.Data;

public sealed class DatabaseMigratorTests : IDisposable
{
    private const int LastFolderVersion = 14;

    private const string InsertTwoMoviesSql = """
        INSERT INTO movies (id, tmdb_id, file_name, title, created_at, updated_at)
        VALUES
            (1, 329, 'Jurassic Park (1993) [tmdbid=329].mkv', 'Jurassic Park', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z'),
            (2, 22, 'Pirates des Caraïbes (2003) [tmdbid=22].mkv', 'Pirates des Caraïbes', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z');
        """;

    private readonly TemporaryDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void LoadEmbedded_FindsInitialSchema()
    {
        var migrations = DatabaseMigration.LoadEmbedded();

        var first = Assert.Single(migrations, migration => migration.Version == 1);
        Assert.Equal("initial_schema", first.Name);
    }

    [Fact]
    public async Task MigrateAsync_OnNewDatabase_CreatesSchemaWithoutBackup()
    {
        var migrator = CreateMigrator();

        var result = await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.True(result.WasCreated);
        Assert.Equal(0, result.PreviousVersion);
        Assert.Equal(migrator.LatestVersion, result.CurrentVersion);
        Assert.Null(result.BackupPath);
        Assert.Equal(migrator.LatestVersion, await _database.ExecuteScalarAsync("PRAGMA user_version;"));
        Assert.Equal(2, await _database.ExecuteScalarAsync(
            "SELECT COUNT(*) FROM sqlite_schema WHERE type = 'table' AND name IN ('movies', 'duels');"));
    }

    [Fact]
    public async Task MigrateAsync_EnablesWriteAheadLogging()
    {
        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);

        await using var connection = await _database.ConnectionFactory.OpenConnectionAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode;";

        Assert.Equal("wal", await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task MigrateAsync_WhenAlreadyUpToDate_DoesNothing()
    {
        var migrator = CreateMigrator();
        await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        var result = await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.False(result.WasCreated);
        Assert.False(result.WasUpgraded);
        Assert.Null(result.BackupPath);
        Assert.False(Directory.Exists(_database.BackupsDirectory));
    }

    [Fact]
    public async Task MigrateAsync_OnExistingDatabase_BacksUpBeforeUpgradingAndKeepsData()
    {
        var version1 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version == 1).ToList();
        await CreateMigrator(version1).MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync(InsertTwoMoviesSql);

        var version2 = new DatabaseMigration(2, "add_test_column", "ALTER TABLE movies ADD COLUMN test_column TEXT;");
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 14, 30, 15, TimeSpan.Zero));
        var migrator = CreateMigrator([.. version1, version2], timeProvider);

        var result = await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.True(result.WasUpgraded);
        Assert.Equal(1, result.PreviousVersion);
        Assert.Equal(2, result.CurrentVersion);
        Assert.Equal(Path.Combine(_database.BackupsDirectory, "mooltymovie-v1-2026-12-20-143015.db"), result.BackupPath);
        Assert.True(File.Exists(result.BackupPath));
        Assert.Equal(2, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT COUNT(test_column) FROM movies;"));
    }

    [Fact]
    public async Task MigrateAsync_ToProfiles_MovesExistingRankingToTheFirstProfile()
    {
        var upToVersion3 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version <= 3).ToList();
        await CreateMigrator(upToVersion3).MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync(InsertTwoMoviesSql);
        await _database.ExecuteAsync("""
            INSERT INTO movies (id, file_name, title, created_at, updated_at)
            VALUES (3, 'c.mkv', 'C', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z');
            UPDATE movies SET elo_rating = 1520, duel_count = 1, win_count = 1, last_duel_at = '2026-12-20T11:00:00Z' WHERE id = 1;
            UPDATE movies SET elo_rating = 1480, duel_count = 1, win_count = 0, last_duel_at = '2026-12-20T11:00:00Z' WHERE id = 2;
            UPDATE movies SET exclusion_reason = 'not_seen' WHERE id = 3;
            INSERT INTO duels (left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-20T11:00:00Z');
            """);

        var result = await MigrateUpToAsync(LastFolderVersion);

        Assert.True(result.WasUpgraded);
        Assert.NotNull(result.BackupPath);
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM profiles;"));
        Assert.Equal(3, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies;"));
        Assert.Equal(3, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM profile_movies WHERE profile_id = 1;"));
        Assert.Equal(1520, await _database.ExecuteScalarAsync("SELECT elo_rating FROM profile_movies WHERE movie_id = 1;"));
        Assert.Equal(["not_seen"], await _database.QueryStringsAsync("SELECT exclusion_reason FROM profile_movies WHERE movie_id = 3;"));
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels WHERE profile_id = 1;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM pragma_table_info('movies') WHERE name = 'elo_rating';"));
        Assert.Equal(1, await _database.ExecuteScalarAsync("PRAGMA foreign_keys;"));
    }

    [Fact]
    public async Task MigrateAsync_WhenDatabaseIsNewerThanApplication_Throws()
    {
        await _database.ExecuteAsync("PRAGMA user_version = 99;");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task MigrateAsync_FromVersion4_KeepsTheProfiles()
    {
        await MigrateUpToAsync(4);
        await _database.ExecuteAsync("INSERT INTO profiles (name, is_child, created_at, updated_at) VALUES ('Tom', 1, '2026-12-22', '2026-12-22');");

        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Moi", "Tom"], await _database.QueryStringsAsync("SELECT name FROM profiles ORDER BY id;"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigrateAsync_WithoutChildProfiles_TurnsThemIntoNormalOnesAndKeepsTheirDuels(bool isLinked)
    {
        await MigrateUpToAsync(13);
        await _database.ExecuteAsync(InsertTwoMoviesSql);
        await _database.ExecuteAsync("""
            UPDATE movies SET for_children = 1, for_children_updated_at = '2026-12-22' WHERE id = 1;
            INSERT INTO profiles (id, name, kind, source, created_at, updated_at) VALUES (2, 'Tom', 'child', 'catalog', '2026-12-22', '2026-12-22');
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at) VALUES (2, 1, 1520, 1, 1, '2026-12-22'), (2, 2, 1480, 1, 0, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (2, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-22');
            """);
        if (isLinked)
        {
            await _database.ExecuteAsync("UPDATE sync_state SET group_id = 'g', is_tracking = 1;");
        }

        const string keptSql = """
            SELECT id || '|' || sync_id || '|' || name || '|' || source || '|' || updated_at FROM profiles
            UNION ALL SELECT profile_id || '|' || movie_id || '|' || elo_rating || '|' || duel_count FROM profile_movies
            UNION ALL SELECT sync_id || '|' || position || '|' || winner_movie_id FROM duels
            UNION ALL SELECT id || '|' || sync_id || '|' || title || '|' || updated_at FROM movies;
            """;
        var before = await _database.QueryStringsAsync(keptSql);

        var result = await MigrateUpToAsync(LastFolderVersion);

        Assert.NotNull(result.BackupPath);
        Assert.Equal(before, await _database.QueryStringsAsync(keptSql));
        Assert.Equal(0, await _database.ExecuteScalarAsync(
            "SELECT (SELECT COUNT(*) FROM pragma_table_info('profiles') WHERE name = 'kind') + (SELECT COUNT(*) FROM pragma_table_info('movies') WHERE name LIKE 'for_children%');"));

        await _database.ExecuteAsync("UPDATE profiles SET name = 'Thomas' WHERE id = 2; UPDATE movies SET in_library_updated_at = '2026-12-29' WHERE id = 1;");
        Assert.Equal(isLinked ? ["movie", "profile"] : [], await _database.QueryStringsAsync("SELECT entity FROM sync_outbox ORDER BY entity;"));
    }

    [Fact]
    public async Task MigrateAsync_ToCatalog_KeepsTheLibraryAndItsRankings()
    {
        var upToVersion5 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version <= 5).ToList();
        await CreateMigrator(upToVersion5).MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync(InsertTwoMoviesSql);
        await _database.ExecuteAsync("""
            UPDATE movies SET poster_file_name = '329.jpg', for_children = 1, is_present = 0 WHERE id = 1;
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at) VALUES (1, 1, 1520, 1, 1, '2026-12-22'), (1, 2, 1480, 1, 0, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (1, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-22');
            """);
        const string moviesSql = "SELECT id || '|' || tmdb_id || '|' || file_name || '|' || title || '|' || COALESCE(poster_file_name, '') || '|' || is_present || '|' || created_at || '|' || updated_at FROM movies ORDER BY id;";
        var before = await _database.QueryStringsAsync(moviesSql);

        var result = await MigrateUpToAsync(LastFolderVersion);

        Assert.NotNull(result.BackupPath);
        Assert.Equal(before, await _database.QueryStringsAsync(moviesSql));
        Assert.Equal(["library"], await _database.QueryStringsAsync("SELECT source FROM profiles;"));
        Assert.Equal(2, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM profile_movies;"));
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE is_in_catalog = 1 OR catalog_id IS NOT NULL;"));
    }

    [Fact]
    public async Task MigrateAsync_ToTheAdultFlag_KeepsFolderPostersAndForgetsTheReceivedOnes()
    {
        var upToVersion12 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version <= 12).ToList();
        await CreateMigrator(upToVersion12).MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync("""
            INSERT INTO movies (file_name, title, tmdb_poster_path, poster_file_name, created_at, updated_at) VALUES
                ('a.mkv', 'A', '/a.jpg', '1.jpg', '2026-12-20', '2026-12-20'),
                ('import:b', 'B', '/b.jpg', '2.jpg', '2026-12-20', '2026-12-20'),
                ('import:c', 'C', '/c.jpg', 'local-3.jpg', '2026-12-20', '2026-12-20');
            """);

        await MigrateUpToAsync(LastFolderVersion);

        Assert.Equal(["A|/a.jpg|1.jpg|?", "B|-|-|?", "C|/c.jpg|local-3.jpg|?"], await _database.QueryStringsAsync(
            "SELECT title || '|' || COALESCE(tmdb_poster_path, '-') || '|' || COALESCE(poster_file_name, '-') || '|' || COALESCE(is_adult, '?') FROM movies ORDER BY id;"));
    }

    [Fact]
    public async Task MigrateAsync_FromVersion6_TurnsArthouseProfilesIntoGeneralOnesAndKeepsTheirRankings()
    {
        var upToVersion6 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version <= 6).ToList();
        await CreateMigrator(upToVersion6).MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync(InsertTwoMoviesSql);
        await _database.ExecuteAsync("""
            INSERT INTO profiles (id, name, kind, source, created_at, updated_at)
            VALUES (2, 'Emma', 'arthouse', 'library', '2026-12-22', '2026-12-22'), (3, 'Tom', 'child', 'both', '2026-12-22', '2026-12-22');
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at) VALUES (2, 1, 1520, 1, 1, '2026-12-22'), (2, 2, 1480, 1, 0, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (2, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-22');
            """);

        var result = await MigrateUpToAsync(LastFolderVersion);

        Assert.NotNull(result.BackupPath);
        Assert.Equal(
            ["Moi|catalog", "Emma|library", "Tom|both"],
            await _database.QueryStringsAsync("SELECT name || '|' || source FROM profiles ORDER BY id;"));
        Assert.Equal(2, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM profile_movies WHERE profile_id = 2;"));
        Assert.Equal(1520, await _database.ExecuteScalarAsync("SELECT elo_rating FROM profile_movies WHERE profile_id = 2 AND movie_id = 1;"));
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels WHERE profile_id = 2;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM pragma_table_info('movies') WHERE name = 'for_arthouse';"));
    }

    [Fact]
    public async Task MigrateAsync_FromVersion8_NumbersDuelsInTheirOrderAndKeepsScores()
    {
        var upToVersion8 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version <= 8).ToList();
        await CreateMigrator(upToVersion8).MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync(InsertTwoMoviesSql);
        await _database.ExecuteAsync("""
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at) VALUES (1, 1, 1520, 3, 2, '2026-12-22'), (1, 2, 1480, 3, 1, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (1, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-22T10:00:05Z'),
                   (1, 1, 2, 2, 1520, 1480, 1500, 1500, '2026-12-22T10:00:05Z'),
                   (1, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-22T09:00:00Z'),
                   (1, 1, 2, NULL, 1520, 1480, 1520, 1480, '2026-12-22T11:00:00Z');
            """);
        const string duelsSql = "SELECT id || '|' || left_elo_before || '|' || right_elo_before || '|' || left_elo_after || '|' || right_elo_after || '|' || created_at FROM duels ORDER BY ";
        const string figuresSql = "SELECT movie_id || '|' || elo_rating || '|' || duel_count || '|' || win_count FROM profile_movies ORDER BY movie_id;";
        var duels = await _database.QueryStringsAsync(duelsSql + "id;");
        var figures = await _database.QueryStringsAsync(figuresSql);

        await MigrateUpToAsync(LastFolderVersion);

        Assert.Equal(duels, await _database.QueryStringsAsync(duelsSql + "position;"));
        Assert.Equal(figures, await _database.QueryStringsAsync(figuresSql));
        Assert.Equal(4, await _database.ExecuteScalarAsync("SELECT COUNT(DISTINCT position) FROM duels;"));
        Assert.Equal(4, await _database.ExecuteScalarAsync("SELECT COUNT(DISTINCT sync_id) FROM duels;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT (SELECT COUNT(*) FROM movies WHERE sync_id IS NULL) + (SELECT COUNT(*) FROM profiles WHERE sync_id IS NULL);"));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(LastFolderVersion)]
    public async Task MigrateAsync_ToCatalogMovies_KeepsOnlyTheirDuelsAndReplaysThem(int previousVersion)
    {
        await MigrateUpToAsync(previousVersion);
        await _database.ExecuteAsync("""
            INSERT INTO movies (id, tmdb_id, catalog_id, file_name, title, is_present, is_in_catalog, created_at, updated_at) VALUES
                (1, 597, NULL, 'Titanic (1997) [tmdbid=597].mkv', 'Titanic', 1, 0, '2026-12-20', '2026-12-20'),
                (2, 999999, NULL, 'Vacances.mkv', 'Vacances', 1, 0, '2026-12-20', '2026-12-20'),
                (3, 578, 'Q189505', NULL, 'Les Dents de la mer', 0, 1, '2026-12-20', '2026-12-20'),
                (4, NULL, NULL, 'Sans numéro.mkv', 'Sans numéro', 1, 0, '2026-12-20', '2026-12-20');
            INSERT INTO profiles (id, name, source, created_at, updated_at) VALUES (2, 'Léa', 'both', '2026-12-20', '2026-12-20');
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, exclusion_reason, updated_at) VALUES
                (1, 1, 1530, 3, 2, NULL, '2026-12-22'), (1, 2, 1490, 2, 1, NULL, '2026-12-22'), (1, 3, 1480, 1, 0, 'not_seen', '2026-12-22'),
                (2, 2, 1520, 1, 1, NULL, '2026-12-22'), (2, 4, 1480, 1, 0, NULL, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at) VALUES
                (1, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-22T10:00:00Z'),
                (1, 1, 3, 1, 1520, 1500, 1539, 1481, '2026-12-22T10:01:00Z'),
                (1, 2, 1, 2, 1480, 1539, 1502, 1517, '2026-12-22T10:02:00Z'),
                (2, 2, 4, 2, 1500, 1500, 1520, 1480, '2026-12-22T10:03:00Z');
            """);

        var result = await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);

        Assert.True(File.Exists(result.BackupPath));
        Assert.Equal(["1|Q44578|Titanic", "3|Q189505|Les Dents de la mer"], await _database.QueryStringsAsync("SELECT id || '|' || catalog_id || '|' || title FROM movies ORDER BY id;"));
        Assert.Equal(["Moi", "Léa"], await _database.QueryStringsAsync("SELECT name FROM profiles ORDER BY id;"));
        Assert.Equal(["1|3|1|1500.0|1520.0|1480.0"], await _database.QueryStringsAsync(
            "SELECT left_movie_id || '|' || right_movie_id || '|' || winner_movie_id || '|' || left_elo_before || '|' || left_elo_after || '|' || right_elo_after FROM duels;"));
        Assert.Equal(["1|1|1520.0|1|1|-", "1|3|1480.0|1|0|not_seen"], await _database.QueryStringsAsync(
            "SELECT profile_id || '|' || movie_id || '|' || elo_rating || '|' || duel_count || '|' || win_count || '|' || COALESCE(exclusion_reason, '-') FROM profile_movies ORDER BY movie_id;"));
        Assert.Empty(await _database.QueryStringsAsync("SELECT \"table\" FROM pragma_foreign_key_check;"));
    }

    [Fact]
    public async Task MigrateAsync_ToCatalogMovies_ForgetsTheLinkWithTheOtherDevices()
    {
        await MigrateUpToAsync(LastFolderVersion);
        await _database.ExecuteAsync("""
            UPDATE sync_state SET group_id = 'g', is_tracking = 1, cursor = 12;
            INSERT INTO sync_outbox (entity, record_id) VALUES ('movie', 'x');
            """);

        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, await _database.ExecuteScalarAsync(
            "SELECT (SELECT COUNT(*) FROM sync_state WHERE group_id IS NOT NULL OR is_tracking = 1 OR cursor > 0) + (SELECT COUNT(*) FROM sync_outbox) + (SELECT COUNT(*) FROM sync_deferred);"));
    }

    [Fact]
    public async Task MigrateAsync_WhenMigrationFails_RollsBackAndKeepsVersion()
    {
        var version1 = DatabaseMigration.LoadEmbedded().Where(migration => migration.Version == 1).ToList();
        await CreateMigrator(version1).MigrateAsync(TestContext.Current.CancellationToken);

        var broken = new DatabaseMigration(2, "broken", "CREATE TABLE half_done (id INTEGER PRIMARY KEY); SELECT * FROM missing_table;");

        await Assert.ThrowsAsync<SqliteException>(
            () => CreateMigrator([.. version1, broken]).MigrateAsync(TestContext.Current.CancellationToken));

        Assert.Equal(1, await _database.ExecuteScalarAsync("PRAGMA user_version;"));
        Assert.Equal(0, await _database.ExecuteScalarAsync(
            "SELECT COUNT(*) FROM sqlite_schema WHERE name = 'half_done';"));
    }

    private Task<DatabaseMigrationResult> MigrateUpToAsync(int version) =>
        CreateMigrator([.. DatabaseMigration.LoadEmbedded().Where(migration => migration.Version <= version)]).MigrateAsync(TestContext.Current.CancellationToken);

    private DatabaseMigrator CreateMigrator(
        IReadOnlyList<DatabaseMigration>? migrations = null,
        TimeProvider? timeProvider = null) =>
        new(
            _database.ConnectionFactory,
            _database.BackupsDirectory,
            timeProvider ?? TimeProvider.System,
            migrations ?? DatabaseMigration.LoadEmbedded());

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
