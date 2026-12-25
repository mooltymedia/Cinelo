INSERT INTO profile_movies (profile_id, movie_id, exclusion_reason, updated_at)
SELECT 1, id, 'not_seen', '2026-12-20T10:00:00Z'
FROM movies
WHERE catalog_id NOT IN ('Q44578', 'Q128518') OR catalog_id IS NULL
ON CONFLICT (profile_id, movie_id) DO UPDATE SET exclusion_reason = excluded.exclusion_reason;
