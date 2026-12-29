CREATE TABLE movies_new (
    id INTEGER PRIMARY KEY,
    tmdb_id INTEGER UNIQUE,
    file_name TEXT UNIQUE,
    catalog_id TEXT UNIQUE,
    title TEXT NOT NULL,
    original_title TEXT,
    release_year INTEGER,
    runtime_minutes INTEGER,
    genres TEXT,
    director TEXT,
    overview TEXT,
    tmdb_poster_path TEXT,
    poster_file_name TEXT,
    metadata_updated_at TEXT,
    catalog_themes TEXT,
    for_children INTEGER CHECK (for_children IN (0, 1)),
    for_arthouse INTEGER CHECK (for_arthouse IN (0, 1)),
    is_present INTEGER NOT NULL DEFAULT 1 CHECK (is_present IN (0, 1)),
    is_in_catalog INTEGER NOT NULL DEFAULT 0 CHECK (is_in_catalog IN (0, 1)),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    CHECK (file_name IS NOT NULL OR catalog_id IS NOT NULL),
    CHECK (is_present = 0 OR file_name IS NOT NULL),
    CHECK (is_in_catalog = 0 OR catalog_id IS NOT NULL)
) STRICT;

INSERT INTO movies_new (
    id, tmdb_id, file_name, title, original_title, release_year, runtime_minutes, genres, director, overview,
    tmdb_poster_path, poster_file_name, metadata_updated_at, for_children, for_arthouse, is_present, created_at, updated_at)
SELECT
    id, tmdb_id, file_name, title, original_title, release_year, runtime_minutes, genres, director, overview,
    tmdb_poster_path, poster_file_name, metadata_updated_at, for_children, for_arthouse, is_present, created_at, updated_at
FROM movies;

DROP TABLE movies;
ALTER TABLE movies_new RENAME TO movies;

CREATE INDEX ix_movies_is_present ON movies (is_present);

ALTER TABLE profiles ADD COLUMN source TEXT NOT NULL DEFAULT 'library' CHECK (source IN ('library', 'catalog', 'both'));

UPDATE profiles
SET source = 'catalog'
WHERE NOT EXISTS (SELECT 1 FROM movies)
  AND NOT EXISTS (SELECT 1 FROM duels);
