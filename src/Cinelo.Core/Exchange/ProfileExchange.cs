using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Cinelo.Core.Data;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Exchange;

public sealed class ProfileExchange(
    ISqliteConnectionFactory connectionFactory,
    IProfileRepository profileRepository,
    IMovieRepository movieRepository,
    string backupsDirectory,
    TimeProvider timeProvider) : IProfileExchange
{
    public string GetFileName(string profileName)
    {
        ArgumentNullException.ThrowIfNull(profileName);

        var forbidden = "<>:\"/\\|?*";
        var name = string.Concat(profileName.Trim().Select(character =>
            char.IsControl(character) || forbidden.Contains(character, StringComparison.Ordinal) ? '-' : character));
        return $"Cinelo - {name}{ProfileFile.Extension}";
    }

    public async Task ExportAsync(long profileId, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        var file = await CreateFileAsync(profileId, cancellationToken);
        await JsonSerializer.SerializeAsync(destination, file, ProfileFileJsonContext.Default.ProfileFile, cancellationToken);
    }

    private async Task<ProfileFile> CreateFileAsync(long profileId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var profile = await connection.QuerySingleAsync<ProfileRow>(new CommandDefinition(
            "SELECT name, kind, source FROM profiles WHERE id = @ProfileId;",
            new { ProfileId = profileId },
            transaction,
            cancellationToken: cancellationToken));

        var movies = (await connection.QueryAsync<MovieRow>(new CommandDefinition(
            """
            SELECT m.id, m.title, m.original_title, m.release_year, m.runtime_minutes, m.director, m.genres,
                   m.catalog_id, m.catalog_themes, m.tmdb_id, m.for_children,
                   p.elo_rating, COALESCE(p.duel_count, 0) AS duel_count, COALESCE(p.win_count, 0) AS win_count,
                   p.exclusion_reason, p.last_duel_at,
                   CASE WHEN @HasLibrary AND m.file_name IS NOT NULL THEN m.is_present END AS in_library
            FROM movies m
            LEFT JOIN profile_movies p ON p.movie_id = m.id AND p.profile_id = @ProfileId
            WHERE p.movie_id IS NOT NULL
               OR (@HasLibrary AND m.file_name IS NOT NULL)
               OR m.for_children IS NOT NULL
               OR m.id IN (SELECT left_movie_id FROM duels WHERE profile_id = @ProfileId)
               OR m.id IN (SELECT right_movie_id FROM duels WHERE profile_id = @ProfileId)
            ORDER BY m.id;
            """,
            new { ProfileId = profileId, HasLibrary = profile.Source != ProfileSourceCodes.Catalog },
            transaction,
            cancellationToken: cancellationToken))).ToList();

        var duels = await connection.QueryAsync<Duels.DuelRecord>(new CommandDefinition(
            "SELECT * FROM duels WHERE profile_id = @ProfileId ORDER BY position, sync_id;",
            new { ProfileId = profileId },
            transaction,
            cancellationToken: cancellationToken));

        var indexes = movies.Select((movie, index) => (movie.Id, index)).ToDictionary(entry => entry.Id, entry => entry.index);

        var file = new ProfileFile
        {
            Format = ProfileFile.FormatName,
            Version = ProfileFile.CurrentVersion,
            ExportedAt = timeProvider.GetUtcNow(),
            Name = profile.Name,
            Kind = profile.Kind,
            Source = profile.Source,
            Movies = [.. movies.Select(ToFileMovie)],
            Duels = [.. duels.Select(duel => new ProfileFileDuel
            {
                Left = indexes[duel.LeftMovieId],
                Right = indexes[duel.RightMovieId],
                Winner = duel.WinnerMovieId is { } winner ? indexes[winner] : null,
                LeftEloBefore = duel.LeftEloBefore,
                RightEloBefore = duel.RightEloBefore,
                LeftEloAfter = duel.LeftEloAfter,
                RightEloAfter = duel.RightEloAfter,
                CreatedAt = duel.CreatedAt,
            })],
        };

        return file;
    }

    public Task<ProfileFile> ReadAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        return ProfileFileReader.ReadAsync(source, cancellationToken);
    }

    public async Task<Profile?> FindExistingAsync(ProfileFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        return (await profileRepository.GetAllAsync(cancellationToken))
            .FirstOrDefault(profile => string.Equals(profile.Name, file.Name!.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public async Task<long> ImportAsync(ProfileFile file, bool includeLibrary = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var existing = await FindExistingAsync(file, cancellationToken);
        if (existing is not null)
        {
            await SaveBackupAsync(existing.Id, existing.Name, cancellationToken);
        }

        var fileMovies = file.Movies!;
        var movies = await movieRepository.GetAllAsync(cancellationToken);
        var matches = MovieMatcher.Match(fileMovies, movies);
        var catalogIds = movies.Select(movie => movie.CatalogId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var tmdbIds = movies.Select(movie => movie.TmdbId).OfType<int>().ToHashSet();
        var now = timeProvider.GetUtcNow();

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var profileId = existing?.Id ?? await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO profiles (name, kind, source, created_at, updated_at)
            VALUES (@Name, @Kind, @Source, @Now, @Now)
            RETURNING id;
            """,
            new
            {
                Name = file.Name!.Trim(),
                file.Kind,
                file.Source,
                Now = now,
            },
            transaction,
            cancellationToken: cancellationToken));

        if (includeLibrary)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                $"UPDATE profiles SET source = @Source, updated_at = {ChangeDates.Next("updated_at")} WHERE id = @ProfileId;",
                new { ProfileId = profileId, file.Source, Timestamp = now },
                transaction,
                cancellationToken: cancellationToken));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM duels WHERE profile_id = @ProfileId; DELETE FROM profile_movies WHERE profile_id = @ProfileId;",
            new { ProfileId = profileId },
            transaction,
            cancellationToken: cancellationToken));

        var movieIds = new long[fileMovies.Count];
        for (var index = 0; index < fileMovies.Count; index++)
        {
            var movie = fileMovies[index];
            movieIds[index] = matches[index] ?? await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO movies (
                    tmdb_id, catalog_id, catalog_themes, title, original_title, release_year, runtime_minutes, director, genres,
                    is_present, is_in_catalog, created_at, updated_at)
                VALUES (
                    @TmdbId, @CatalogId, @CatalogThemes, @Title, @OriginalTitle, @ReleaseYear, @RuntimeMinutes, @Director, @Genres,
                    0, 0, @Now, @Now)
                RETURNING id;
                """,
                new
                {
                    TmdbId = movie.TmdbId is { } tmdbId && tmdbIds.Add(tmdbId) ? movie.TmdbId : null,
                    CatalogId = movie.CatalogId is { } catalogId && catalogIds.Add(catalogId) ? catalogId : ImportedMovieIds.Create(),
                    movie.CatalogThemes,
                    movie.Title,
                    movie.OriginalTitle,
                    movie.ReleaseYear,
                    movie.RuntimeMinutes,
                    movie.Director,
                    movie.Genres,
                    Now = now,
                },
                transaction,
                cancellationToken: cancellationToken));
        }

        if (includeLibrary)
        {
            await SaveLibraryAsync(connection, transaction, fileMovies, movieIds, now, cancellationToken);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET for_children = @ForChildren, for_children_updated_at = @Now, updated_at = @Now WHERE id = @MovieId AND for_children IS NULL;",
            fileMovies
                .Select((movie, index) => new { MovieId = movieIds[index], movie.ForChildren, Now = now })
                .Where(movie => movie.ForChildren is not null),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, exclusion_reason, last_duel_at, updated_at)
            VALUES (@ProfileId, @MovieId, @EloRating, @DuelCount, @WinCount, @ExclusionReason, @LastDuelAt, @Now);
            """,
            fileMovies
                .Select((movie, index) => new
                {
                    ProfileId = profileId,
                    MovieId = movieIds[index],
                    movie.EloRating,
                    movie.DuelCount,
                    movie.WinCount,
                    movie.ExclusionReason,
                    movie.LastDuelAt,
                    Now = now,
                })
                .Where(movie => movie.EloRating is not null),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (@ProfileId, @LeftMovieId, @RightMovieId, @WinnerMovieId, @LeftEloBefore, @RightEloBefore, @LeftEloAfter, @RightEloAfter, @CreatedAt);
            """,
            file.Duels!.Select(duel => new Duels.DuelRecord
            {
                ProfileId = profileId,
                LeftMovieId = movieIds[duel.Left],
                RightMovieId = movieIds[duel.Right],
                WinnerMovieId = duel.Winner is { } winner ? movieIds[winner] : null,
                LeftEloBefore = duel.LeftEloBefore,
                RightEloBefore = duel.RightEloBefore,
                LeftEloAfter = duel.LeftEloAfter,
                RightEloAfter = duel.RightEloAfter,
                CreatedAt = duel.CreatedAt,
            }),
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return profileId;
    }

    private static async Task SaveLibraryAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        IReadOnlyList<ProfileFileMovie> fileMovies,
        long[] movieIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < fileMovies.Count; index++)
        {
            var movie = fileMovies[index];
            if (movie.InLibrary is not { } isPresent)
            {
                continue;
            }

            await connection.ExecuteAsync(new CommandDefinition(
                $"""
                UPDATE movies
                SET file_name = COALESCE(file_name, @FileName),
                    is_present = @IsPresent,
                    title = @Title,
                    original_title = COALESCE(@OriginalTitle, original_title),
                    release_year = COALESCE(@ReleaseYear, release_year),
                    runtime_minutes = COALESCE(@RuntimeMinutes, runtime_minutes),
                    director = COALESCE(@Director, director),
                    genres = COALESCE(@Genres, genres),
                    in_library = @IsPresent,
                    in_library_updated_at = {ChangeDates.Next("in_library_updated_at")},
                    updated_at = @Now
                WHERE id = @MovieId;
                """,
                new
                {
                    MovieId = movieIds[index],
                    FileName = ImportedMovieIds.Create(),
                    IsPresent = isPresent,
                    movie.Title,
                    movie.OriginalTitle,
                    movie.ReleaseYear,
                    movie.RuntimeMinutes,
                    movie.Director,
                    movie.Genres,
                    Now = now,
                    Timestamp = now,
                },
                transaction,
                cancellationToken: cancellationToken));
        }
    }

    public async Task SaveBackupAsync(long profileId, string profileName, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(backupsDirectory);
        var timestamp = timeProvider.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var path = Path.Combine(backupsDirectory, $"{timestamp} {GetFileName(profileName)}");
        await using var stream = File.Create(path);
        await ExportAsync(profileId, stream, cancellationToken);
    }

    private static ProfileFileMovie ToFileMovie(MovieRow movie) => new()
    {
        Title = movie.Title,
        OriginalTitle = movie.OriginalTitle,
        ReleaseYear = movie.ReleaseYear,
        RuntimeMinutes = movie.RuntimeMinutes,
        Director = movie.Director,
        Genres = movie.Genres,
        CatalogId = ImportedMovieIds.IsImported(movie.CatalogId) ? null : movie.CatalogId,
        CatalogThemes = movie.CatalogThemes,
        TmdbId = movie.TmdbId,
        ForChildren = movie.ForChildren,
        EloRating = movie.EloRating,
        DuelCount = movie.DuelCount,
        WinCount = movie.WinCount,
        ExclusionReason = movie.ExclusionReason,
        LastDuelAt = movie.LastDuelAt,
        InLibrary = movie.InLibrary,
    };

    private sealed class ProfileRow
    {
        public required string Name { get; init; }

        public required string Kind { get; init; }

        public required string Source { get; init; }
    }

    private sealed class MovieRow
    {
        public long Id { get; init; }

        public required string Title { get; init; }

        public string? OriginalTitle { get; init; }

        public int? ReleaseYear { get; init; }

        public int? RuntimeMinutes { get; init; }

        public string? Director { get; init; }

        public string? Genres { get; init; }

        public string? CatalogId { get; init; }

        public string? CatalogThemes { get; init; }

        public int? TmdbId { get; init; }

        public bool? ForChildren { get; init; }

        public double? EloRating { get; init; }

        public int DuelCount { get; init; }

        public int WinCount { get; init; }

        public string? ExclusionReason { get; init; }

        public DateTimeOffset? LastDuelAt { get; init; }

        public bool? InLibrary { get; init; }
    }
}
