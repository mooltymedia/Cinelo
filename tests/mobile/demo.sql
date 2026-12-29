DELETE FROM duels;
DELETE FROM profile_movies;

CREATE TEMP TABLE demo AS
WITH favorites(catalog_id, position) AS (
    VALUES ('Q44578', 1), ('Q128518', 2), ('Q47703', 3), ('Q13417189', 4),
           ('Q484048', 5), ('Q36479', 6), ('Q83495', 7), ('Q132689', 8)),
ordered AS (
    SELECT movies.id, row_number() OVER (
        ORDER BY coalesce(favorites.position, 1000 + movies.id * 7919 % 1009), movies.id) AS position
    FROM movies LEFT JOIN favorites USING (catalog_id)
    WHERE movies.region = 'WORLD'),
rated AS (
    SELECT id, position,
        CASE WHEN position <= 8 THEN 1759.0 - 17 * position ELSE 1654.0 - 1.6 * position END AS elo,
        CASE WHEN position <= 8 THEN 36 - 2 * position ELSE 8 + position * 31 % 24 END AS duels
    FROM ordered WHERE position <= 180)
SELECT id, position, elo, duels,
    CAST(round(duels * CASE WHEN position <= 8 THEN 0.9 - 0.012 * position ELSE 0.5 + (elo - 1500) * 0.0016 END) AS INTEGER) AS wins
FROM rated;

INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, last_duel_at, updated_at)
SELECT 1, id, elo, duels, wins, '2026-12-20T10:00:00Z', '2026-12-20T10:00:00Z'
FROM demo;

WITH RECURSIVE numbers(n) AS (SELECT 0 UNION ALL SELECT n + 1 FROM numbers WHERE n < (SELECT sum(duels) / 2 - 1 FROM demo))
INSERT INTO duels (
    profile_id, left_movie_id, right_movie_id, winner_movie_id,
    left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
SELECT 1, winner.id, loser.id, winner.id, 1500, 1500, 1510, 1490, '2026-12-20T10:00:00Z'
FROM numbers
JOIN demo AS winner ON winner.position = 9 + n % 80
JOIN demo AS loser ON loser.position = 91 + n % 85;

DROP TABLE demo;
