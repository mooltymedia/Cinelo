CREATE TABLE sync_state (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    device_id TEXT NOT NULL,
    device_location TEXT,
    group_id TEXT,
    group_key BLOB,
    cursor INTEGER NOT NULL DEFAULT 0,
    cursor_proof BLOB,
    is_tracking INTEGER NOT NULL DEFAULT 0 CHECK (is_tracking IN (0, 1)),
    last_synced_at TEXT
) STRICT;
INSERT INTO sync_state (id, device_id) VALUES (1, lower(hex(randomblob(16))));

CREATE TABLE sync_outbox (
    seq INTEGER PRIMARY KEY AUTOINCREMENT,
    entity TEXT NOT NULL,
    record_id TEXT NOT NULL
) STRICT;

CREATE TABLE sync_deferred (
    entity TEXT NOT NULL,
    record_id TEXT NOT NULL,
    content BLOB NOT NULL,
    PRIMARY KEY (entity, record_id)
) STRICT, WITHOUT ROWID;

ALTER TABLE movies ADD COLUMN is_shared INTEGER NOT NULL DEFAULT 0;

CREATE TRIGGER trg_duels_outbox AFTER UPDATE OF sync_id ON duels
WHEN OLD.sync_id IS NULL AND (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id)
    SELECT 'movie', sync_id FROM movies WHERE id IN (NEW.left_movie_id, NEW.right_movie_id) AND is_shared = 0;
    UPDATE movies SET is_shared = 1 WHERE id IN (NEW.left_movie_id, NEW.right_movie_id) AND is_shared = 0;
    INSERT INTO sync_outbox (entity, record_id) VALUES ('duel', NEW.sync_id);
END;

CREATE TRIGGER trg_cancelled_duels_outbox AFTER INSERT ON cancelled_duels
WHEN (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('duel', NEW.sync_id);
END;

CREATE TRIGGER trg_profiles_outbox AFTER UPDATE OF sync_id, name, kind, source, reset_position ON profiles
WHEN (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('profile', NEW.sync_id);
END;

CREATE TRIGGER trg_deleted_profiles_outbox AFTER INSERT ON deleted_profiles
WHEN (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('profile', NEW.sync_id);
END;

CREATE TRIGGER trg_movies_outbox AFTER UPDATE OF for_children_updated_at ON movies
WHEN (SELECT is_tracking FROM sync_state) = 1 AND NEW.for_children_updated_at IS NOT OLD.for_children_updated_at
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('movie', NEW.sync_id);
    UPDATE movies SET is_shared = 1 WHERE id = NEW.id;
END;

CREATE TRIGGER trg_profile_movies_insert_outbox AFTER INSERT ON profile_movies
WHEN (SELECT is_tracking FROM sync_state) = 1 AND NEW.exclusion_updated_at IS NOT NULL
BEGIN
    INSERT INTO sync_outbox (entity, record_id) SELECT 'movie', sync_id FROM movies WHERE id = NEW.movie_id AND is_shared = 0;
    UPDATE movies SET is_shared = 1 WHERE id = NEW.movie_id AND is_shared = 0;
    INSERT INTO sync_outbox (entity, record_id)
    SELECT 'exclusion', p.sync_id || ':' || m.sync_id FROM profiles p, movies m WHERE p.id = NEW.profile_id AND m.id = NEW.movie_id;
END;

CREATE TRIGGER trg_profile_movies_update_outbox AFTER UPDATE OF exclusion_updated_at ON profile_movies
WHEN (SELECT is_tracking FROM sync_state) = 1 AND NEW.exclusion_updated_at IS NOT OLD.exclusion_updated_at
BEGIN
    INSERT INTO sync_outbox (entity, record_id) SELECT 'movie', sync_id FROM movies WHERE id = NEW.movie_id AND is_shared = 0;
    UPDATE movies SET is_shared = 1 WHERE id = NEW.movie_id AND is_shared = 0;
    INSERT INTO sync_outbox (entity, record_id)
    SELECT 'exclusion', p.sync_id || ':' || m.sync_id FROM profiles p, movies m WHERE p.id = NEW.profile_id AND m.id = NEW.movie_id;
END;
