namespace SpatialLife.Infrastructure.Storage
{
    /// <summary>
    /// Store schema version 1. Published: never edit; add a migration to a new version instead (AGENTS.md §1.3).
    /// </summary>
    internal static class SqliteSchema
    {
        public const string MetaNodeId = "node_id";
        public const string MetaCreatedAtMs = "created_at_ms";

        public const string Version1 = @"
CREATE TABLE meta (
    key   TEXT PRIMARY KEY NOT NULL,
    value TEXT NOT NULL
);
CREATE TABLE events (
    seq            INTEGER PRIMARY KEY AUTOINCREMENT,
    id             TEXT    NOT NULL UNIQUE,
    type           TEXT    NOT NULL,
    schema_version INTEGER NOT NULL,
    hlc_wall_ms    INTEGER NOT NULL,
    hlc_counter    INTEGER NOT NULL,
    node           TEXT    NOT NULL,
    source         TEXT    NOT NULL,
    domain         TEXT    NOT NULL,
    lease_epoch    INTEGER,
    branch_id      TEXT,
    correlation_id TEXT,
    payload        TEXT    NOT NULL
);
CREATE INDEX events_hlc ON events (hlc_wall_ms, hlc_counter);
CREATE TRIGGER events_no_update BEFORE UPDATE ON events
BEGIN SELECT RAISE(ABORT, 'events are append-only'); END;
CREATE TRIGGER events_no_delete BEFORE DELETE ON events
BEGIN SELECT RAISE(ABORT, 'events are append-only'); END;
CREATE TRIGGER events_no_replace BEFORE INSERT ON events
WHEN EXISTS (SELECT 1 FROM events WHERE seq = NEW.seq OR id = NEW.id)
BEGIN SELECT RAISE(ABORT, 'events are append-only'); END;
CREATE TABLE snapshots (
    local_seq      INTEGER PRIMARY KEY AUTOINCREMENT,
    id             TEXT    NOT NULL UNIQUE,
    component      TEXT    NOT NULL,
    branch_id      TEXT,
    schema_version INTEGER NOT NULL,
    at_seq         INTEGER NOT NULL,
    hlc_wall_ms    INTEGER NOT NULL,
    hlc_counter    INTEGER NOT NULL,
    lease_epoch    INTEGER,
    payload        BLOB    NOT NULL
);
CREATE INDEX snapshots_component ON snapshots (component, branch_id, local_seq);
";
    }
}
