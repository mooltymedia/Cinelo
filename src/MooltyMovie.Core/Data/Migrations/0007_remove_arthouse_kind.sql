ALTER TABLE profiles ADD COLUMN new_kind TEXT NOT NULL DEFAULT 'general' CHECK (new_kind IN ('general', 'child'));

UPDATE profiles SET new_kind = 'child' WHERE kind = 'child';

ALTER TABLE profiles DROP COLUMN kind;

ALTER TABLE profiles RENAME COLUMN new_kind TO kind;

ALTER TABLE movies DROP COLUMN for_arthouse;
