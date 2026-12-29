using System.Data.Common;
using Dapper;
using Microsoft.Data.Sqlite;

namespace MooltyMovie.Core.Sync;

internal static class RankingReplay
{
    public static async Task<IReadOnlyList<string>> RunAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        long profileId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var duels = await QueryAsync<DuelRow>(
            connection, transaction, "SELECT * FROM duels WHERE profile_id = @ProfileId;", new { ProfileId = profileId }, cancellationToken);
        var result = DuelReplay.Run(duels.Select(duel => duel.ToReplayDuel()));

        await ExecuteAsync(
            connection,
            transaction,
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
            }),
            cancellationToken);

        var rankedMovieIds = await QueryAsync<long>(
            connection, transaction, "SELECT movie_id FROM profile_movies WHERE profile_id = @ProfileId;", new { ProfileId = profileId }, cancellationToken);

        await ExecuteAsync(
            connection,
            transaction,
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
            }),
            cancellationToken);

        var duplicateIds = result.Duplicates.Select(duel => duel.SyncId).ToList();
        await ExecuteAsync(
            connection,
            transaction,
            """
            INSERT OR IGNORE INTO cancelled_duels (sync_id, profile_id) VALUES (@SyncId, @ProfileId);
            DELETE FROM duels WHERE sync_id = @SyncId;
            """,
            duplicateIds.Select(syncId => new { SyncId = syncId, ProfileId = profileId }),
            cancellationToken);
        return duplicateIds;
    }

    private static Task<IEnumerable<T>> QueryAsync<T>(
        SqliteConnection connection, DbTransaction transaction, string sql, object parameters, CancellationToken cancellationToken) =>
        connection.QueryAsync<T>(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));

    private static Task<int> ExecuteAsync(
        SqliteConnection connection, DbTransaction transaction, string sql, object parameters, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));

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
