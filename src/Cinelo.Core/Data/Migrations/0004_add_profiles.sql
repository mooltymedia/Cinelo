CREATE TABLE profiles (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE COLLATE NOCASE CHECK (length(trim(name)) > 0),
    is_child INTEGER NOT NULL DEFAULT 0 CHECK (is_child IN (0, 1)),
    last_used_at TEXT,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL
) STRICT;

INSERT INTO profiles (id, name, is_child, last_used_at, created_at, updated_at)
VALUES (
    1,
    'Moi',
    0,
    strftime('%Y-%m-%dT%H:%M:%SZ', 'now'),
    strftime('%Y-%m-%dT%H:%M:%SZ', 'now'),
    strftime('%Y-%m-%dT%H:%M:%SZ', 'now'));

CREATE TABLE movies_new (
    id INTEGER PRIMARY KEY,
    tmdb_id INTEGER UNIQUE,
    file_name TEXT NOT NULL UNIQUE,
    title TEXT NOT NULL,
    original_title TEXT,
    release_year INTEGER,
    runtime_minutes INTEGER,
    genres TEXT,
    director TEXT,
    overview TEXT,
    tmdb_poster_path TEXT,
    poster_file_name TEXT,
    metadata_updated_at TEXT,
    for_children INTEGER CHECK (for_children IN (0, 1)),
    is_present INTEGER NOT NULL DEFAULT 1 CHECK (is_present IN (0, 1)),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL
) STRICT;

INSERT INTO movies_new (
    id, tmdb_id, file_name, title, original_title, release_year, runtime_minutes, genres, director, overview,
    tmdb_poster_path, poster_file_name, metadata_updated_at, is_present, created_at, updated_at)
SELECT
    id, tmdb_id, file_name, title, original_title, release_year, runtime_minutes, genres, director, overview,
    tmdb_poster_path, poster_file_name, metadata_updated_at, is_present, created_at, updated_at
FROM movies;

CREATE TABLE profile_movies (
    profile_id INTEGER NOT NULL REFERENCES profiles (id) ON DELETE CASCADE,
    movie_id INTEGER NOT NULL REFERENCES movies (id) ON DELETE CASCADE,
    elo_rating REAL NOT NULL DEFAULT 1500,
    duel_count INTEGER NOT NULL DEFAULT 0,
    win_count INTEGER NOT NULL DEFAULT 0,
    exclusion_reason TEXT CHECK (exclusion_reason IN ('not_seen', 'not_interested')),
    last_duel_at TEXT,
    updated_at TEXT NOT NULL,
    PRIMARY KEY (profile_id, movie_id),
    CHECK (duel_count >= 0),
    CHECK (win_count BETWEEN 0 AND duel_count)
) STRICT, WITHOUT ROWID;

INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, exclusion_reason, last_duel_at, updated_at)
SELECT 1, id, elo_rating, duel_count, win_count, exclusion_reason, last_duel_at, updated_at
FROM movies
WHERE duel_count > 0 OR exclusion_reason IS NOT NULL OR elo_rating <> 1500;

CREATE TABLE duels_new (
    id INTEGER PRIMARY KEY,
    profile_id INTEGER NOT NULL REFERENCES profiles (id) ON DELETE CASCADE,
    left_movie_id INTEGER NOT NULL REFERENCES movies (id),
    right_movie_id INTEGER NOT NULL REFERENCES movies (id),
    winner_movie_id INTEGER REFERENCES movies (id),
    left_elo_before REAL NOT NULL,
    right_elo_before REAL NOT NULL,
    left_elo_after REAL NOT NULL,
    right_elo_after REAL NOT NULL,
    created_at TEXT NOT NULL,
    CHECK (left_movie_id <> right_movie_id),
    CHECK (winner_movie_id IS NULL OR winner_movie_id IN (left_movie_id, right_movie_id))
) STRICT;

INSERT INTO duels_new (
    id, profile_id, left_movie_id, right_movie_id, winner_movie_id,
    left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
SELECT
    id, 1, left_movie_id, right_movie_id, winner_movie_id,
    left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at
FROM duels;

DROP TABLE duels;
DROP TABLE movies;
ALTER TABLE movies_new RENAME TO movies;
ALTER TABLE duels_new RENAME TO duels;

CREATE INDEX ix_movies_is_present ON movies (is_present);
CREATE INDEX ix_profile_movies_movie_id ON profile_movies (movie_id);
CREATE INDEX ix_duels_profile_id_id ON duels (profile_id, id);
CREATE INDEX ix_duels_left_movie_id ON duels (left_movie_id);
CREATE INDEX ix_duels_right_movie_id ON duels (right_movie_id);
CREATE INDEX ix_duels_winner_movie_id ON duels (winner_movie_id);
