ALTER TABLE movies ADD COLUMN is_adult INTEGER CHECK (is_adult IN (0, 1));

UPDATE movies
SET tmdb_poster_path = NULL,
    poster_file_name = NULL
WHERE file_name LIKE 'import:%' AND COALESCE(poster_file_name, '') NOT LIKE 'local-%';
