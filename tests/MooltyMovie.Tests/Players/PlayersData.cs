using MooltyMovie.Tests.Data;

namespace MooltyMovie.Tests.Players;

internal static class PlayersData
{
    public static Task AddProfileAsync(TemporaryDatabase database, long id, int duels) => database.ExecuteAsync(
        $"""
        INSERT INTO profiles (id, name, sync_id, created_at, updated_at)
        VALUES ({id}, 'Profil {id}', '{new string('a', 31)}{id}', '2026-12-29', '2026-12-29')
        ON CONFLICT (id) DO UPDATE SET sync_id = excluded.sync_id;
        INSERT INTO movies (id, catalog_id, title, is_in_catalog, created_at, updated_at)
        VALUES
            (1, 'Q1', 'Un', 1, '2026-12-29', '2026-12-29'),
            (2, 'Q2', 'Deux', 1, '2026-12-29', '2026-12-29'),
            (3, 'Q3', 'Trois', 1, '2026-12-29', '2026-12-29');
        INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, exclusion_reason, updated_at)
        VALUES
            ({id}, 1, 1600, {duels}, {duels}, NULL, '2026-12-29'),
            ({id}, 2, 1400, {duels}, 0, NULL, '2026-12-29'),
            ({id}, 3, 1500, {duels}, 0, 'not_seen', '2026-12-29');
        """);
}
