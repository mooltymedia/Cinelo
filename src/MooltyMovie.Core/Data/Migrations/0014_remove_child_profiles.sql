DROP TRIGGER trg_profiles_outbox;
ALTER TABLE profiles DROP COLUMN kind;
CREATE TRIGGER trg_profiles_outbox AFTER UPDATE OF sync_id, name, source, reset_position ON profiles
WHEN (SELECT is_tracking FROM sync_state) = 1
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('profile', NEW.sync_id);
END;

DROP TRIGGER trg_movies_outbox;
ALTER TABLE movies DROP COLUMN for_children;
ALTER TABLE movies DROP COLUMN for_children_updated_at;
CREATE TRIGGER trg_movies_outbox AFTER UPDATE OF in_library_updated_at, metadata_updated_at ON movies
WHEN (SELECT is_tracking FROM sync_state) = 1
    AND (NEW.in_library_updated_at IS NOT OLD.in_library_updated_at
        OR (NEW.metadata_updated_at IS NOT OLD.metadata_updated_at AND NEW.is_present = 1 AND NEW.file_name NOT LIKE 'import:%'))
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('movie', NEW.sync_id);
    UPDATE movies SET is_shared = 1 WHERE id = NEW.id;
END;
