CREATE TABLE movies (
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
    poster_file_name TEXT,
    metadata_updated_at TEXT,
    elo_rating REAL NOT NULL DEFAULT 1500,
    duel_count INTEGER NOT NULL DEFAULT 0,
    win_count INTEGER NOT NULL DEFAULT 0,
    is_present INTEGER NOT NULL DEFAULT 1 CHECK (is_present IN (0, 1)),
    last_duel_at TEXT,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    CHECK (duel_count >= 0),
    CHECK (win_count BETWEEN 0 AND duel_count)
) STRICT;

CREATE INDEX ix_movies_is_present_duel_count ON movies (is_present, duel_count);

CREATE TABLE duels (
    id INTEGER PRIMARY KEY,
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

CREATE INDEX ix_duels_left_movie_id ON duels (left_movie_id);
CREATE INDEX ix_duels_right_movie_id ON duels (right_movie_id);
CREATE INDEX ix_duels_created_at ON duels (created_at);
