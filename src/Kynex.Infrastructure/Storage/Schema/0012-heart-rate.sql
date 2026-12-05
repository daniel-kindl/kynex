-- Heart rate capture (R-014 to R-017, HR-001 step 1). The address identifies a sensor so that Kynex can connect to it
-- again. The name is the advertised name, for the user only.
CREATE TABLE heart_rate_sensor (
    address TEXT NOT NULL PRIMARY KEY CHECK (length(address) BETWEEN 1 AND 64),
    name TEXT NOT NULL CHECK (length(name) <= 248)
) STRICT;

-- The sensor that the user prefers. One row at most. No row means that the user has not selected a sensor.
CREATE TABLE preferred_sensor (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    address TEXT NOT NULL REFERENCES heart_rate_sensor (address)
) STRICT;

-- The heart rate ledger of a session: each sample and each sensor event, in the order of receipt. The times are phone
-- receipt times: received_utc from the monotonic clock of the process, received_elapsed_ticks the monotonic time in
-- 100 ns ticks. A sample keeps the raw value as the sensor sent it. A gap is an explicit event. Kynex never fills it.
CREATE TABLE heart_rate_entry (
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    sequence INTEGER NOT NULL CHECK (sequence >= 1),
    kind TEXT NOT NULL CHECK (kind IN (
        'sample', 'connected', 'disconnected', 'reconnecting', 'stale', 'permission-denied', 'bluetooth-off',
        'source-changed', 'stopped')),
    sensor_address TEXT REFERENCES heart_rate_sensor (address),
    received_utc TEXT NOT NULL,
    received_elapsed_ticks INTEGER NOT NULL,
    beats_per_minute INTEGER CHECK (beats_per_minute BETWEEN 0 AND 65535),
    contact TEXT CHECK (contact IN ('not-supported', 'not-detected', 'detected')),
    PRIMARY KEY (session_id, sequence),
    CHECK ((kind = 'sample') = (beats_per_minute IS NOT NULL)),
    CHECK ((kind = 'sample') = (contact IS NOT NULL)),
    CHECK (kind <> 'sample' OR sensor_address IS NOT NULL)
) STRICT;

-- A ledger entry is an immutable source observation (invariant 3). No session edit can change it.
CREATE TRIGGER heart_rate_entry_immutable BEFORE UPDATE ON heart_rate_entry
BEGIN
    SELECT RAISE(ABORT, 'A heart rate entry cannot change.');
END;
