CREATE TABLE players_state (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    is_shared INTEGER CHECK (is_shared IN (0, 1)),
    answered_at INTEGER NOT NULL DEFAULT 0,
    ranking BLOB,
    ranking_tag TEXT,
    ranking_read_at INTEGER NOT NULL DEFAULT 0
) STRICT;
INSERT INTO players_state (id) VALUES (1);

CREATE TABLE players_sent (
    player_id TEXT PRIMARY KEY,
    secret TEXT NOT NULL,
    content_hash TEXT NOT NULL,
    sent_at INTEGER NOT NULL
) STRICT, WITHOUT ROWID;
