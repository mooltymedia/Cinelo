ALTER TABLE movies ADD COLUMN exclusion_reason TEXT CHECK (exclusion_reason IN ('not_seen', 'not_interested'));
