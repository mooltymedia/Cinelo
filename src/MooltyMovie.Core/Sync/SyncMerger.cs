using System.Data.Common;
using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.Core.Sync;

internal sealed class SyncMerger(
    SqliteConnection connection,
    DbTransaction transaction,
    DateTimeOffset now,
    CancellationToken cancellationToken)
{
    private readonly List<SyncRecord> _deferred = [];
    private readonly HashSet<long> _changedProfileIds = [];
    private readonly HashSet<long> _profileIdsToReplay = [];
    private readonly HashSet<string> _profilesToSend = new(StringComparer.Ordinal);
    private readonly HashSet<string> _cancelledDuelsToSend = new(StringComparer.Ordinal);

    private Dictionary<string, long> _movieIds = [];
    private Dictionary<string, ProfileState> _profiles = [];
    private HashSet<string> _deletedProfiles = [];

    public async Task<SyncMergeResult> MergeAsync(IReadOnlyList<SyncRecord> records)
    {
        _deferred.AddRange(records.Where(record => !record.IsKnown));
        var groups = records.Where(record => record.IsValid).ToLookup(record => record.Entity, StringComparer.Ordinal);

        await LoadAsync();
        await MergeProfilesAsync([.. groups[SyncRecord.Profile]]);
        await MergeDuelsAsync([.. groups[SyncRecord.Duel]]);
        await MergeExclusionsAsync(groups[SyncRecord.Exclusion]);

        foreach (var profileId in _profileIdsToReplay)
        {
            await ReplayAsync(profileId);
        }

        return new SyncMergeResult([.. _changedProfileIds.Order()], _deferred, await ReadToSendAsync());
    }

    private async Task LoadAsync()
    {
        var movies = await QueryAsync<(string CatalogId, long Id)>("SELECT catalog_id, id FROM movies;");
        var profiles = await QueryAsync<ProfileState>("SELECT id, sync_id, name, movie_selection, reset_position, updated_at FROM profiles;");

        _movieIds = movies.ToDictionary(movie => movie.CatalogId, movie => movie.Id, StringComparer.Ordinal);
        _profiles = profiles.ToDictionary(profile => profile.SyncId, StringComparer.Ordinal);
        _deletedProfiles = (await QueryAsync<string>("SELECT sync_id FROM deleted_profiles;")).ToHashSet(StringComparer.Ordinal);
    }

    private async Task<long> GetMovieIdAsync(string catalogId)
    {
        if (!_movieIds.TryGetValue(catalogId, out var id))
        {
            id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO movies (catalog_id, title, is_in_catalog, created_at, updated_at)
                VALUES (@CatalogId, @CatalogId, 0, @Now, @Now)
                RETURNING id;
                """,
                new { CatalogId = catalogId, Now = now },
                transaction,
                cancellationToken: cancellationToken));
            _movieIds.Add(catalogId, id);
        }

        return id;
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
                MovieSelection = KnownSelection(record) ?? MovieSelections.ToCode(Profile.Default.MovieSelection),
                ResetPosition = record.ResetPosition ?? 0,
                UpdatedAt = record.UpdatedAt!.Value,
                HasChanged = true,
            });
            return;
        }

        var name = record.Name!.Trim();
        var selection = KnownSelection(record) ?? profile.MovieSelection;
        var order = Compare(record.UpdatedAt!.Value, name, profile.UpdatedAt, profile.Name);
        order = order != 0 ? order : string.CompareOrdinal(selection, profile.MovieSelection);
        if (order > 0)
        {
            profile.Name = name;
            profile.MovieSelection = selection;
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

    private static string? KnownSelection(SyncRecord record) =>
        MovieSelections.FromCode(record.MovieSelection) is { } selection ? MovieSelections.ToCode(selection) : null;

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
                MovieSelection = MovieSelections.ToCode(Profile.Default.MovieSelection),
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
                    INSERT INTO profiles (sync_id, name, movie_selection, reset_position, created_at, updated_at)
                    VALUES (@SyncId, @Name, @MovieSelection, @ResetPosition, @UpdatedAt, @UpdatedAt)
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
                    SET name = @Name, movie_selection = @MovieSelection, reset_position = @ResetPosition, updated_at = @UpdatedAt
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

            var leftMovieId = await GetMovieIdAsync(record.LeftMovieId!);
            var rightMovieId = await GetMovieIdAsync(record.RightMovieId!);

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
                    LeftMovieId = leftMovieId,
                    RightMovieId = rightMovieId,
                    WinnerMovieId = record.WinnerMovieId is null ? (long?)null : record.WinnerMovieId == record.LeftMovieId ? leftMovieId : rightMovieId,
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

            var movieId = await GetMovieIdAsync(record.MovieId!);
            var current = await connection.QuerySingleOrDefaultAsync<ExclusionRow>(new CommandDefinition(
                """
                SELECT exclusion_reason,
                       COALESCE(exclusion_updated_at, CASE WHEN exclusion_reason IS NOT NULL THEN updated_at END) AS exclusion_updated_at
                FROM profile_movies
                WHERE profile_id = @ProfileId AND movie_id = @MovieId;
                """,
                new { ProfileId = profile.Id, MovieId = movieId },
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
                new { ProfileId = profile.Id, MovieId = movieId, record.ExclusionReason, record.UpdatedAt, Now = now });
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

        _cancelledDuelsToSend.UnionWith(await RankingReplay.RunAsync(connection, transaction, profileId, now, cancellationToken));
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

        public required string MovieSelection { get; set; }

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
}
