using System.Data.Common;
using System.Globalization;
using Cinelo.Core.Exchange;
using Cinelo.Core.Profiles;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Sync;

internal sealed class SyncMerger(
    SqliteConnection connection,
    DbTransaction transaction,
    DateTimeOffset now,
    CancellationToken cancellationToken)
{
    private readonly List<SyncRecord> _deferred = [];
    private readonly HashSet<long> _changedProfileIds = [];
    private readonly HashSet<long> _profileIdsToReplay = [];
    private readonly HashSet<string> _moviesToSend = new(StringComparer.Ordinal);
    private readonly HashSet<string> _profilesToSend = new(StringComparer.Ordinal);
    private readonly HashSet<string> _cancelledDuelsToSend = new(StringComparer.Ordinal);

    private SyncMovieResolver _movies = new([], []);
    private Dictionary<string, ProfileState> _profiles = [];
    private HashSet<string> _deletedProfiles = [];
    private bool _hasFolder;
    private bool _isLibraryChanged;

    public async Task<SyncMergeResult> MergeAsync(IReadOnlyList<SyncRecord> records)
    {
        _deferred.AddRange(records.Where(record => !record.IsKnown));
        var groups = records.Where(record => record.IsValid).ToLookup(record => record.Entity, StringComparer.Ordinal);

        await LoadAsync();
        await MergeMoviesAsync(groups[SyncRecord.Movie]);
        await MergeProfilesAsync([.. groups[SyncRecord.Profile]]);
        await MergeDuelsAsync([.. groups[SyncRecord.Duel]]);
        await MergeExclusionsAsync(groups[SyncRecord.Exclusion]);

        if (_isLibraryChanged)
        {
            _changedProfileIds.UnionWith(_profiles.Values.Where(profile => profile.Source != ProfileSourceCodes.Catalog).Select(profile => profile.Id));
        }

        foreach (var profileId in _profileIdsToReplay)
        {
            await ReplayAsync(profileId);
        }

        return new SyncMergeResult([.. _changedProfileIds.Order()], _deferred, await ReadToSendAsync());
    }

    private async Task LoadAsync()
    {
        var movies = (await QueryAsync<SyncMovieRow>(
            """
            SELECT id, sync_id, catalog_id, tmdb_id, title, release_year, for_children, for_children_updated_at,
                   file_name, is_present, in_library, in_library_updated_at
            FROM movies
            ORDER BY id;
            """)).ToList();
        var aliases = await QueryAsync<(string SyncId, long MovieId)>("SELECT sync_id, movie_id FROM movie_aliases;");
        var profiles = await QueryAsync<ProfileState>("SELECT id, sync_id, name, kind, source, reset_position, updated_at FROM profiles;");

        _hasFolder = movies.Any(movie => movie.IsInFolder);
        _movies = new SyncMovieResolver(movies, aliases);
        _profiles = profiles.ToDictionary(profile => profile.SyncId, StringComparer.Ordinal);
        _deletedProfiles = (await QueryAsync<string>("SELECT sync_id FROM deleted_profiles;")).ToHashSet(StringComparer.Ordinal);
    }

    private async Task MergeMoviesAsync(IEnumerable<SyncRecord> records)
    {
        foreach (var record in records)
        {
            var movie = _movies.Find(record.Id);
            if (movie is null && (movie = _movies.Match(record)) is not null)
            {
                await ExecuteAsync(
                    "INSERT INTO movie_aliases (sync_id, movie_id) VALUES (@SyncId, @MovieId);",
                    new { SyncId = record.Id, MovieId = movie.Id });
                _movies.AddAlias(record.Id, movie);
            }

            movie ??= await AddMovieAsync(record);
            await MergeLibraryAsync(record, movie);

            if (record.UpdatedAt is { } updatedAt
                && Compare(updatedAt, Rank(record.ForChildren), movie.ForChildrenUpdatedAt, Rank(movie.ForChildren)) > 0)
            {
                var hasChanged = movie.ForChildren != record.ForChildren;
                movie.ForChildren = record.ForChildren;
                movie.ForChildrenUpdatedAt = updatedAt;
                await ExecuteAsync(
                    "UPDATE movies SET for_children = @ForChildren, for_children_updated_at = @UpdatedAt, updated_at = @Now WHERE id = @Id;",
                    new { movie.Id, movie.ForChildren, UpdatedAt = updatedAt, Now = now });

                if (hasChanged)
                {
                    _changedProfileIds.UnionWith(_profiles.Values.Where(profile => profile.Kind == ProfileKindCodes.Child).Select(profile => profile.Id));
                }
            }
        }
    }

    private async Task MergeLibraryAsync(SyncRecord record, SyncMovieRow movie)
    {
        if (record.InLibrary is not { } inLibrary || record.LibraryUpdatedAt is not { } updatedAt)
        {
            return;
        }

        var order = Compare(updatedAt, Rank(inLibrary), movie.InLibraryUpdatedAt, Rank(movie.InLibrary));
        if (order < 0)
        {
            return;
        }

        if (order > 0)
        {
            var isReasserted = movie.IsInFolder && !inLibrary;
            movie.InLibrary = isReasserted || inLibrary;
            movie.InLibraryUpdatedAt = isReasserted ? updatedAt.AddSeconds(1) : updatedAt;
            await ExecuteAsync(
                "UPDATE movies SET in_library = @InLibrary, in_library_updated_at = @InLibraryUpdatedAt WHERE id = @Id;",
                movie);

            if (isReasserted)
            {
                _moviesToSend.Add(movie.SyncId);
            }
        }

        if (_hasFolder)
        {
            return;
        }

        var hasChanged = movie.IsPresent != inLibrary;
        movie.IsPresent = inLibrary;
        movie.FileName ??= ImportedMovieIds.Create();
        var isUpdated = await ExecuteAsync(
            """
            UPDATE movies
            SET file_name = @FileName, is_present = @IsPresent, genres = COALESCE(@Genres, genres),
                tmdb_poster_path = COALESCE(@TmdbPosterPath, tmdb_poster_path), updated_at = @Now
            WHERE id = @Id
              AND (file_name IS NOT @FileName
                OR is_present <> @IsPresent
                OR genres IS NOT COALESCE(@Genres, genres)
                OR tmdb_poster_path IS NOT COALESCE(@TmdbPosterPath, tmdb_poster_path));
            UPDATE movies
            SET title = @Title,
                original_title = COALESCE(@OriginalTitle, original_title),
                release_year = COALESCE(@ReleaseYear, release_year),
                runtime_minutes = COALESCE(@RuntimeMinutes, runtime_minutes),
                director = COALESCE(@Director, director),
                updated_at = @Now
            WHERE id = @Id
              AND catalog_id LIKE 'import:%'
              AND metadata_updated_at IS NULL
              AND (title <> @Title
                OR original_title IS NOT COALESCE(@OriginalTitle, original_title)
                OR release_year IS NOT COALESCE(@ReleaseYear, release_year)
                OR runtime_minutes IS NOT COALESCE(@RuntimeMinutes, runtime_minutes)
                OR director IS NOT COALESCE(@Director, director));
            """,
            new
            {
                movie.Id,
                movie.FileName,
                movie.IsPresent,
                record.Title,
                record.OriginalTitle,
                record.ReleaseYear,
                record.RuntimeMinutes,
                record.Director,
                record.Genres,
                record.TmdbPosterPath,
                Now = now,
            }) > 0;

        if (hasChanged || (isUpdated && inLibrary))
        {
            _isLibraryChanged = true;
        }
    }

    private async Task<SyncMovieRow> AddMovieAsync(SyncRecord record)
    {
        var catalogId = record.CatalogId ?? ImportedMovieIds.Create();
        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO movies (
                sync_id, tmdb_id, catalog_id, catalog_themes, title, original_title, release_year, runtime_minutes, director, genres,
                is_present, is_in_catalog, created_at, updated_at)
            VALUES (
                @Id, @TmdbId, @CatalogId, @CatalogThemes, @Title, @OriginalTitle, @ReleaseYear, @RuntimeMinutes, @Director, @Genres,
                0, 0, @Now, @Now)
            RETURNING id;
            """,
            new
            {
                record.Id,
                record.TmdbId,
                CatalogId = catalogId,
                record.CatalogThemes,
                record.Title,
                record.OriginalTitle,
                record.ReleaseYear,
                record.RuntimeMinutes,
                record.Director,
                record.Genres,
                Now = now,
            },
            transaction,
            cancellationToken: cancellationToken));

        var movie = new SyncMovieRow
        {
            Id = id,
            SyncId = record.Id,
            CatalogId = catalogId,
            TmdbId = record.TmdbId,
            Title = record.Title!,
            ReleaseYear = record.ReleaseYear,
        };
        _movies.Add(movie);
        return movie;
    }

    private async Task MergeProfilesAsync(IReadOnlyList<SyncRecord> records)
    {
        foreach (var record in records.Where(record => record.IsDeleted == true && _deletedProfiles.Add(record.Id)))
        {
            await ExecuteAsync(
                "INSERT INTO deleted_profiles (sync_id) VALUES (@Id); DELETE FROM profiles WHERE sync_id = @Id;",
                new { record.Id });

            if (_profiles.Remove(record.Id, out var deleted))
            {
                _changedProfileIds.Add(deleted.Id);
            }
        }

        foreach (var record in records.Where(record => record.IsDeleted != true))
        {
            if (_deletedProfiles.Contains(record.Id))
            {
                _profilesToSend.Add(record.Id);
                continue;
            }

            MergeProfile(record);
        }

        SeparateNames();
        await SaveProfilesAsync();
    }

    private void MergeProfile(SyncRecord record)
    {
        if (!_profiles.TryGetValue(record.Id, out var profile))
        {
            _profiles.Add(record.Id, new ProfileState
            {
                SyncId = record.Id,
                Name = record.Name!.Trim(),
                Kind = record.Kind!,
                Source = record.Source!,
                ResetPosition = record.ResetPosition ?? 0,
                UpdatedAt = record.UpdatedAt!.Value,
                HasChanged = true,
            });
            return;
        }

        var name = record.Name!.Trim();
        var order = Compare(
            record.UpdatedAt!.Value,
            $"{name}\n{record.Kind}\n{record.Source}",
            profile.UpdatedAt,
            $"{profile.Name}\n{profile.Kind}\n{profile.Source}");
        if (order > 0)
        {
            profile.Name = name;
            profile.Kind = record.Kind!;
            profile.Source = record.Source!;
            profile.UpdatedAt = record.UpdatedAt.Value;
            profile.HasChanged = true;
        }

        var resetPosition = record.ResetPosition ?? 0;
        if (resetPosition > profile.ResetPosition)
        {
            profile.ResetPosition = resetPosition;
            profile.HasChanged = true;
            profile.IsReset = true;
        }

        if (order < 0 || resetPosition < profile.ResetPosition)
        {
            _profilesToSend.Add(record.Id);
        }
    }

    private void SeparateNames()
    {
        var names = _profiles.Values.Select(profile => profile.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var profile in _profiles.Values.OrderBy(profile => profile.SyncId, StringComparer.Ordinal))
        {
            if (taken.Add(profile.Name))
            {
                continue;
            }

            var number = 2;
            string name;
            do
            {
                name = string.Create(CultureInfo.InvariantCulture, $"{profile.Name} ({number++})");
            }
            while (!names.Add(name));

            taken.Add(name);
            profile.Name = name;
            profile.UpdatedAt = profile.UpdatedAt.AddSeconds(1);
            profile.HasChanged = true;
            _profilesToSend.Add(profile.SyncId);
        }
    }

    private async Task SaveProfilesAsync()
    {
        if (_profiles.Count == 0)
        {
            _profiles.Add(string.Empty, new ProfileState
            {
                SyncId = Guid.NewGuid().ToString("N"),
                Name = Profile.Default.Name,
                Kind = ProfileKindCodes.General,
                Source = ProfileSourceCodes.Catalog,
                UpdatedAt = now,
                HasChanged = true,
            });
            _profiles = _profiles.Values.ToDictionary(profile => profile.SyncId, StringComparer.Ordinal);
            _profilesToSend.UnionWith(_profiles.Keys);
        }

        var changed = _profiles.Values.Where(profile => profile.HasChanged).ToList();

        await ExecuteAsync("UPDATE profiles SET name = sync_id WHERE id = @Id;", changed.Where(profile => profile.Id != 0));

        foreach (var profile in changed)
        {
            if (profile.Id == 0)
            {
                profile.Id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                    """
                    INSERT INTO profiles (sync_id, name, kind, source, reset_position, created_at, updated_at)
                    VALUES (@SyncId, @Name, @Kind, @Source, @ResetPosition, @UpdatedAt, @UpdatedAt)
                    RETURNING id;
                    """,
                    profile,
                    transaction,
                    cancellationToken: cancellationToken));
            }
            else
            {
                await ExecuteAsync(
                    """
                    UPDATE profiles
                    SET name = @Name, kind = @Kind, source = @Source, reset_position = @ResetPosition, updated_at = @UpdatedAt
                    WHERE id = @Id;
                    """,
                    profile);
            }

            _changedProfileIds.Add(profile.Id);

            if (profile.IsReset)
            {
                await ExecuteAsync("DELETE FROM duels WHERE profile_id = @Id AND position <= @ResetPosition;", profile);
                _profileIdsToReplay.Add(profile.Id);
            }
        }
    }

    private async Task MergeDuelsAsync(IReadOnlyList<SyncRecord> records)
    {
        if (records.Count == 0)
        {
            return;
        }

        var known = (await QueryAsync<string>("SELECT sync_id FROM duels;")).ToHashSet(StringComparer.Ordinal);
        var cancelled = (await QueryAsync<string>("SELECT sync_id FROM cancelled_duels;")).ToHashSet(StringComparer.Ordinal);

        foreach (var record in records.OrderByDescending(record => record.IsDeleted == true))
        {
            if (FindProfile(record) is not { } profile)
            {
                continue;
            }

            if (record.IsDeleted == true)
            {
                if (cancelled.Add(record.Id))
                {
                    await CancelAsync(record.Id, profile.Id);
                }

                if (known.Remove(record.Id))
                {
                    _profileIdsToReplay.Add(profile.Id);
                }

                continue;
            }

            if (cancelled.Contains(record.Id))
            {
                _cancelledDuelsToSend.Add(record.Id);
                continue;
            }

            if (record.Position <= profile.ResetPosition || known.Contains(record.Id))
            {
                continue;
            }

            if (_movies.Find(record.LeftMovieId) is not { } left || _movies.Find(record.RightMovieId) is not { } right)
            {
                _deferred.Add(record);
                continue;
            }

            if (left.Id == right.Id)
            {
                continue;
            }

            known.Add(record.Id);
            _profileIdsToReplay.Add(profile.Id);
            await ExecuteAsync(
                """
                INSERT INTO duels (
                    sync_id, position, profile_id, left_movie_id, right_movie_id, winner_movie_id,
                    left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
                VALUES (
                    @Id, @Position, @ProfileId, @LeftMovieId, @RightMovieId, @WinnerMovieId,
                    @LeftEloBefore, @RightEloBefore, @LeftEloAfter, @RightEloAfter, @CreatedAt);
                """,
                new
                {
                    record.Id,
                    record.Position,
                    ProfileId = profile.Id,
                    LeftMovieId = left.Id,
                    RightMovieId = right.Id,
                    WinnerMovieId = record.WinnerMovieId is null ? (long?)null : record.WinnerMovieId == record.LeftMovieId ? left.Id : right.Id,
                    record.LeftEloBefore,
                    record.RightEloBefore,
                    record.LeftEloAfter,
                    record.RightEloAfter,
                    record.CreatedAt,
                });
        }
    }

    private async Task MergeExclusionsAsync(IEnumerable<SyncRecord> records)
    {
        foreach (var record in records)
        {
            if (FindProfile(record) is not { } profile)
            {
                continue;
            }

            if (_movies.Find(record.MovieId) is not { } movie)
            {
                _deferred.Add(record);
                continue;
            }

            var current = await connection.QuerySingleOrDefaultAsync<ExclusionRow>(new CommandDefinition(
                """
                SELECT exclusion_reason,
                       COALESCE(exclusion_updated_at, CASE WHEN exclusion_reason IS NOT NULL THEN updated_at END) AS exclusion_updated_at
                FROM profile_movies
                WHERE profile_id = @ProfileId AND movie_id = @MovieId;
                """,
                new { ProfileId = profile.Id, MovieId = movie.Id },
                transaction,
                cancellationToken: cancellationToken));

            if (Compare(
                record.UpdatedAt!.Value,
                record.ExclusionReason ?? string.Empty,
                current?.ExclusionUpdatedAt,
                current?.ExclusionReason ?? string.Empty) <= 0)
            {
                continue;
            }

            if (record.ExclusionReason != current?.ExclusionReason)
            {
                _changedProfileIds.Add(profile.Id);
            }

            await ExecuteAsync(
                """
                INSERT INTO profile_movies (profile_id, movie_id, exclusion_reason, exclusion_updated_at, updated_at)
                VALUES (@ProfileId, @MovieId, @ExclusionReason, @UpdatedAt, @Now)
                ON CONFLICT (profile_id, movie_id) DO UPDATE
                SET exclusion_reason = excluded.exclusion_reason,
                    exclusion_updated_at = excluded.exclusion_updated_at,
                    updated_at = excluded.updated_at;
                """,
                new { ProfileId = profile.Id, MovieId = movie.Id, record.ExclusionReason, record.UpdatedAt, Now = now });
        }
    }

    private ProfileState? FindProfile(SyncRecord record)
    {
        if (_profiles.TryGetValue(record.ProfileId!, out var profile))
        {
            return profile;
        }

        if (!_deletedProfiles.Contains(record.ProfileId!))
        {
            _deferred.Add(record);
        }

        return null;
    }

    private async Task ReplayAsync(long profileId)
    {
        _changedProfileIds.Add(profileId);

        var duels = await QueryAsync<DuelRow>("SELECT * FROM duels WHERE profile_id = @ProfileId;", new { ProfileId = profileId });
        var result = DuelReplay.Run(duels.Select(duel => duel.ToReplayDuel()));

        foreach (var duplicate in result.Duplicates)
        {
            await CancelAsync(duplicate.SyncId, profileId);
            _cancelledDuelsToSend.Add(duplicate.SyncId);
        }

        await ExecuteAsync(
            """
            UPDATE duels
            SET left_elo_before = @LeftBefore, right_elo_before = @RightBefore, left_elo_after = @LeftAfter, right_elo_after = @RightAfter,
                recorded_left_elo_before = @RecordedLeftBefore, recorded_right_elo_before = @RecordedRightBefore,
                recorded_left_elo_after = @RecordedLeftAfter, recorded_right_elo_after = @RecordedRightAfter
            WHERE sync_id = @SyncId;
            """,
            result.Changed.Select(duel =>
            {
                var isRecorded = duel.Current == duel.Recorded;
                return new
                {
                    duel.SyncId,
                    duel.Current.LeftBefore,
                    duel.Current.RightBefore,
                    duel.Current.LeftAfter,
                    duel.Current.RightAfter,
                    RecordedLeftBefore = isRecorded ? (double?)null : duel.Recorded.LeftBefore,
                    RecordedRightBefore = isRecorded ? (double?)null : duel.Recorded.RightBefore,
                    RecordedLeftAfter = isRecorded ? (double?)null : duel.Recorded.LeftAfter,
                    RecordedRightAfter = isRecorded ? (double?)null : duel.Recorded.RightAfter,
                };
            }));

        var rankedMovieIds = await QueryAsync<long>(
            "SELECT movie_id FROM profile_movies WHERE profile_id = @ProfileId;", new { ProfileId = profileId });

        await ExecuteAsync(
            """
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, last_duel_at, updated_at)
            VALUES (@ProfileId, @MovieId, @EloRating, @DuelCount, @WinCount, @LastDuelAt, @Now)
            ON CONFLICT (profile_id, movie_id) DO UPDATE
            SET elo_rating = excluded.elo_rating,
                duel_count = excluded.duel_count,
                win_count = excluded.win_count,
                last_duel_at = excluded.last_duel_at,
                updated_at = excluded.updated_at
            WHERE elo_rating <> excluded.elo_rating
               OR duel_count <> excluded.duel_count
               OR win_count <> excluded.win_count
               OR last_duel_at IS NOT excluded.last_duel_at;
            """,
            result.Figures.Keys.Union(rankedMovieIds).Select(movieId =>
            {
                var figures = result.Figures.GetValueOrDefault(movieId, MovieFigures.Initial);
                return new
                {
                    ProfileId = profileId,
                    MovieId = movieId,
                    figures.EloRating,
                    figures.DuelCount,
                    figures.WinCount,
                    figures.LastDuelAt,
                    Now = now,
                };
            }));
    }

    private Task<int> CancelAsync(string syncId, long profileId) => ExecuteAsync(
        """
        INSERT OR IGNORE INTO cancelled_duels (sync_id, profile_id) VALUES (@SyncId, @ProfileId);
        DELETE FROM duels WHERE sync_id = @SyncId;
        """,
        new { SyncId = syncId, ProfileId = profileId });

    private async Task<IReadOnlyList<SyncRecord>> ReadToSendAsync()
    {
        var records = new List<SyncRecord>();
        if (_moviesToSend.Count > 0)
        {
            records.AddRange((await QueryAsync<SyncRecord>(SyncStore.ReadMoviesSql)).Where(record => _moviesToSend.Contains(record.Id)));
        }

        if (_profilesToSend.Count > 0)
        {
            records.AddRange((await QueryAsync<SyncRecord>(SyncStore.ReadProfilesSql)).Where(record => _profilesToSend.Contains(record.Id)));
        }

        if (_cancelledDuelsToSend.Count > 0)
        {
            records.AddRange((await QueryAsync<SyncRecord>(SyncStore.ReadCancelledDuelsSql)).Where(record => _cancelledDuelsToSend.Contains(record.Id)));
        }

        return records;
    }

    private Task<IEnumerable<T>> QueryAsync<T>(string sql, object? parameters = null) =>
        connection.QueryAsync<T>(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));

    private Task<int> ExecuteAsync(string sql, object parameters) =>
        connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));

    private static string Rank(bool? value) => value switch
    {
        null => string.Empty,
        false => "0",
        true => "1",
    };

    private static int Compare(DateTimeOffset receivedAt, string received, DateTimeOffset? currentAt, string current)
    {
        var order = Nullable.Compare(receivedAt, currentAt);
        return order != 0 ? order : string.CompareOrdinal(received, current);
    }

    private sealed class ProfileState
    {
        public long Id { get; set; }

        public required string SyncId { get; init; }

        public required string Name { get; set; }

        public required string Kind { get; set; }

        public required string Source { get; set; }

        public long ResetPosition { get; set; }

        public DateTimeOffset UpdatedAt { get; set; }

        public bool HasChanged { get; set; }

        public bool IsReset { get; set; }
    }

    private sealed class ExclusionRow
    {
        public string? ExclusionReason { get; init; }

        public DateTimeOffset? ExclusionUpdatedAt { get; init; }
    }

    private sealed class DuelRow
    {
        public required string SyncId { get; init; }

        public long Position { get; init; }

        public long LeftMovieId { get; init; }

        public long RightMovieId { get; init; }

        public long? WinnerMovieId { get; init; }

        public DateTimeOffset CreatedAt { get; init; }

        public double LeftEloBefore { get; init; }

        public double RightEloBefore { get; init; }

        public double LeftEloAfter { get; init; }

        public double RightEloAfter { get; init; }

        public double? RecordedLeftEloBefore { get; init; }

        public double? RecordedRightEloBefore { get; init; }

        public double? RecordedLeftEloAfter { get; init; }

        public double? RecordedRightEloAfter { get; init; }

        public ReplayDuel ToReplayDuel() => new(
            SyncId,
            Position,
            LeftMovieId,
            RightMovieId,
            WinnerMovieId,
            CreatedAt,
            new DuelScores(
                RecordedLeftEloBefore ?? LeftEloBefore,
                RecordedRightEloBefore ?? RightEloBefore,
                RecordedLeftEloAfter ?? LeftEloAfter,
                RecordedRightEloAfter ?? RightEloAfter),
            new DuelScores(LeftEloBefore, RightEloBefore, LeftEloAfter, RightEloAfter));
    }
}
