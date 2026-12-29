ALTER TABLE movies ADD COLUMN region TEXT;
ALTER TABLE profiles ADD COLUMN movie_selection TEXT NOT NULL DEFAULT 'french' CHECK (movie_selection IN ('world', 'french', 'english'));

DROP TRIGGER trg_profiles_outbox;
CREATE TRIGGER trg_profiles_outbox AFTER UPDATE OF sync_id, name, movie_selection, reset_position ON profiles
WHEN (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('profile', NEW.sync_id);
END;
