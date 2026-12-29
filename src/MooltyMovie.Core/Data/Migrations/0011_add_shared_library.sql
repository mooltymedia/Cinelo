ALTER TABLE movies ADD COLUMN in_library INTEGER CHECK (in_library IN (0, 1));
ALTER TABLE movies ADD COLUMN in_library_updated_at TEXT;

UPDATE movies
SET in_library = is_present,
    in_library_updated_at = CASE WHEN file_name LIKE 'import:%' THEN '1970-01-01T00:00:00Z' ELSE updated_at END
WHERE file_name IS NOT NULL;

UPDATE movies
SET is_shared = 1
WHERE in_library_updated_at IS NOT NULL AND (SELECT is_tracking FROM sync_state) = 1;

INSERT INTO sync_outbox (entity, record_id)
SELECT 'movie', sync_id FROM movies
WHERE in_library_updated_at IS NOT NULL AND (SELECT is_tracking FROM sync_state) = 1
ORDER BY id;

DROP TRIGGER trg_movies_outbox;
CREATE TRIGGER trg_movies_outbox AFTER UPDATE OF for_children_updated_at, in_library_updated_at, metadata_updated_at ON movies
WHEN (SELECT is_tracking FROM sync_state) = 1
    AND (NEW.for_children_updated_at IS NOT OLD.for_children_updated_at
        OR NEW.in_library_updated_at IS NOT OLD.in_library_updated_at
        OR (NEW.metadata_updated_at IS NOT OLD.metadata_updated_at AND NEW.is_present = 1 AND NEW.file_name NOT LIKE 'import:%'))
BEGIN
    INSERT INTO sync_outbox (entity, record_id) VALUES ('movie', NEW.sync_id);
    UPDATE movies SET is_shared = 1 WHERE id = NEW.id;
END;
