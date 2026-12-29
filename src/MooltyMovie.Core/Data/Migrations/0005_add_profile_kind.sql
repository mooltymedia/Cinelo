ALTER TABLE profiles ADD COLUMN kind TEXT NOT NULL DEFAULT 'general' CHECK (kind IN ('general', 'child', 'arthouse'));

UPDATE profiles SET kind = 'child' WHERE is_child = 1;

ALTER TABLE profiles DROP COLUMN is_child;

ALTER TABLE movies ADD COLUMN for_arthouse INTEGER CHECK (for_arthouse IN (0, 1));
