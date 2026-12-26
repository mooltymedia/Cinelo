INSERT INTO profiles (name, kind, source, created_at, updated_at, last_used_at)
VALUES ('Lou', 'child', 'catalog', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z'),
       ('Alex', 'general', 'catalog', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z');

INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, last_duel_at, updated_at)
SELECT profiles.id, demo.movie_id, demo.elo_rating, demo.duel_count, demo.win_count, demo.last_duel_at, demo.updated_at
FROM profiles CROSS JOIN profile_movies AS demo
WHERE profiles.name = 'Alex' AND demo.profile_id = 1 AND demo.movie_id % 3 = 0;

INSERT INTO duels (
    profile_id, left_movie_id, right_movie_id, winner_movie_id,
    left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
SELECT profiles.id, duels.left_movie_id, duels.right_movie_id, duels.winner_movie_id, 1500, 1500, 1510, 1490, '2026-12-20T10:00:00Z'
FROM profiles CROSS JOIN duels
WHERE duels.profile_id = 1
    AND (profiles.name = 'Alex' AND duels.id % 3 = 0 OR profiles.name = 'Lou' AND duels.id % 11 = 0);
