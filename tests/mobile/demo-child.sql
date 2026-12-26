UPDATE profiles SET last_used_at = '2099-01-01T00:00:00Z' WHERE name = 'Lou';

INSERT INTO profile_movies (profile_id, movie_id, exclusion_reason, updated_at)
SELECT profiles.id, movies.id, 'not_seen', '2026-12-20T10:00:00Z'
FROM profiles CROSS JOIN movies
WHERE profiles.name = 'Lou' AND (movies.catalog_id NOT IN ('Q36479', 'Q170035') OR movies.catalog_id IS NULL)
ON CONFLICT (profile_id, movie_id) DO UPDATE SET exclusion_reason = excluded.exclusion_reason;
