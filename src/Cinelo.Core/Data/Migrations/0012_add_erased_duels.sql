CREATE TABLE erased_duels (
    id INTEGER PRIMARY KEY,
    profile_id INTEGER NOT NULL REFERENCES profiles (id) ON DELETE CASCADE,
    left_movie_id INTEGER NOT NULL REFERENCES movies (id) ON DELETE CASCADE,
    right_movie_id INTEGER NOT NULL REFERENCES movies (id) ON DELETE CASCADE,
    winner_movie_id INTEGER REFERENCES movies (id) ON DELETE CASCADE,
    left_elo_before REAL NOT NULL,
    right_elo_before REAL NOT NULL,
    left_elo_after REAL NOT NULL,
    right_elo_after REAL NOT NULL,
    created_at TEXT NOT NULL,
    erased_at TEXT NOT NULL
) STRICT;
CREATE INDEX ix_erased_duels_profile_id ON erased_duels (profile_id);
CREATE INDEX ix_erased_duels_left_movie_id ON erased_duels (left_movie_id);
CREATE INDEX ix_erased_duels_right_movie_id ON erased_duels (right_movie_id);
CREATE INDEX ix_erased_duels_winner_movie_id ON erased_duels (winner_movie_id);
