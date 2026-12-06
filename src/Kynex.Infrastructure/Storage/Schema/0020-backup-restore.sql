-- The backup and restore of the complete local history (BK-001, AC-034, AC-035, AC-041).
-- restore_marker has one row at most: the last restore that this store got. A restore writes it in the staging copy, so
-- the row comes to the live file only with the copy of the staging copy. At the next launch, Kynex compares the row with
-- the pending marker file of an interrupted restore and so knows whether the copy completed.
-- mode is 'merge' or 'replace'. restored_utc is the time of the restore.
CREATE TABLE restore_marker (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    restore_id TEXT NOT NULL,
    mode TEXT NOT NULL CHECK (mode IN ('merge', 'replace')),
    restored_utc TEXT NOT NULL
) STRICT;

-- One row at most: a random identifier of the installation that created or last adopted this file. Android system
-- backup can bring the file to a new phone. The new installation then finds another identifier in its no-backup folder,
-- and Kynex resets the sync state of the old phone, so the new phone writes its own Health Connect records again.
CREATE TABLE store_installation (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    installation_id TEXT NOT NULL
) STRICT;
