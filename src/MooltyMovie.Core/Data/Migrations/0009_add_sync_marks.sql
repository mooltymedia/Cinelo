ALTER TABLE profiles ADD COLUMN sync_id TEXT;
ALTER TABLE profiles ADD COLUMN reset_position INTEGER NOT NULL DEFAULT 0;
UPDATE profiles SET sync_id = lower(hex(randomblob(16)));
CREATE UNIQUE INDEX ix_profiles_sync_id ON profiles (sync_id);

ALTER TABLE movies ADD COLUMN sync_id TEXT;
ALTER TABLE movies ADD COLUMN for_children_updated_at TEXT;
UPDATE movies
SET sync_id = lower(hex(randomblob(16))),
    for_children_updated_at = CASE WHEN for_children IS NOT NULL THEN updated_at END;
CREATE UNIQUE INDEX ix_movies_sync_id ON movies (sync_id);

ALTER TABLE profile_movies ADD COLUMN exclusion_updated_at TEXT;
UPDATE profile_movies SET exclusion_updated_at = updated_at WHERE exclusion_reason IS NOT NULL;

ALTER TABLE duels ADD COLUMN sync_id TEXT;
ALTER TABLE duels ADD COLUMN position INTEGER;
ALTER TABLE duels ADD COLUMN recorded_left_elo_before REAL;
ALTER TABLE duels ADD COLUMN recorded_right_elo_before REAL;
ALTER TABLE duels ADD COLUMN recorded_left_elo_after REAL;
ALTER TABLE duels ADD COLUMN recorded_right_elo_after REAL;

WITH numbered AS (
    SELECT id, profile_id,
           COALESCE(CAST(strftime('%s', created_at) AS INTEGER) * 1000, 0) AS played_at,
           row_number() OVER (PARTITION BY profile_id ORDER BY id) AS number
    FROM duels),
positioned AS (
    SELECT id, MAX(played_at - number) OVER (PARTITION BY profile_id ORDER BY id) + number AS position
    FROM numbered)
UPDATE duels
SET sync_id = lower(hex(randomblob(16))),
    position = positioned.position
FROM positioned
WHERE positioned.id = duels.id;

CREATE UNIQUE INDEX ix_duels_sync_id ON duels (sync_id);
CREATE INDEX ix_duels_profile_id_position ON duels (profile_id, position);
DROP INDEX ix_duels_profile_id_id;

CREATE TABLE cancelled_duels (
    sync_id TEXT PRIMARY KEY,
    profile_id INTEGER NOT NULL REFERENCES profiles (id) ON DELETE CASCADE
) STRICT, WITHOUT ROWID;
CREATE INDEX ix_cancelled_duels_profile_id ON cancelled_duels (profile_id);

CREATE TABLE deleted_profiles (
    sync_id TEXT PRIMARY KEY
) STRICT, WITHOUT ROWID;

CREATE TABLE movie_aliases (
    sync_id TEXT PRIMARY KEY,
    movie_id INTEGER NOT NULL REFERENCES movies (id) ON DELETE CASCADE
) STRICT, WITHOUT ROWID;
CREATE INDEX ix_movie_aliases_movie_id ON movie_aliases (movie_id);

CREATE TRIGGER trg_profiles_sync_id AFTER INSERT ON profiles
WHEN NEW.sync_id IS NULL
BEGIN
    UPDATE profiles SET sync_id = lower(hex(randomblob(16))) WHERE id = NEW.id;
END;

CREATE TRIGGER trg_movies_sync_id AFTER INSERT ON movies
WHEN NEW.sync_id IS NULL
BEGIN
    UPDATE movies SET sync_id = lower(hex(randomblob(16))) WHERE id = NEW.id;
END;

CREATE TRIGGER trg_duels_sync_id AFTER INSERT ON duels
WHEN NEW.sync_id IS NULL
BEGIN
    UPDATE duels
    SET sync_id = lower(hex(randomblob(16))),
        position = MAX(
            COALESCE(CAST(strftime('%s', NEW.created_at) AS INTEGER) * 1000, 0),
            COALESCE((SELECT MAX(position) FROM duels WHERE profile_id = NEW.profile_id), 0) + 1,
            (SELECT reset_position FROM profiles WHERE id = NEW.profile_id) + 1)
    WHERE id = NEW.id;
END;
