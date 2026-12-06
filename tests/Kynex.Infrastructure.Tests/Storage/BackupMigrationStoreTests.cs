using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// Schema step 20 (`IT`): the migration from schema 19 keeps each row of each table. It only adds the two empty tables
/// of the restore marker and the installation identifier.
/// </summary>
public sealed class BackupMigrationStoreTests : IDisposable
{
    /// <summary>Rows of schema 19 with synthetic values, also in the Health Connect sync tables.</summary>
    private const string FILL_SCHEMA_NINETEEN =
        "INSERT INTO routine VALUES ('r1', 'Legs');"
        + "INSERT INTO workout_session VALUES ('s1', 'completed', 2, 'Felt strong', 60);"
        + "INSERT INTO session_active_period VALUES ('s1', 0, '2026-12-04T18:00:00.0000000+00:00', '2026-12-04T18:30:00.0000000+00:00');"
        + "INSERT INTO workout_tombstone VALUES ('s0', 2, '2026-12-03T10:00:00.0000000+00:00');"
        + "INSERT INTO health_export VALUES ('s1', 2, 1, 0);"
        + "INSERT INTO health_queue VALUES ('s0', 1, 2, 1, '2026-12-04T19:00:00.0000000+00:00', 1, 0);"
        + "INSERT INTO health_sync_state VALUES (1, '2026-12-01T00:00:00Z', 'token-1', 0);"
        + "INSERT INTO health_import VALUES ('com.other.app', 0, 'other-1', NULL, '2026-12-01T00:00:00Z', '2026-12-01T00:30:00Z', NULL, 0, '2026-12-01T00:30:00Z');";

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public void TheMigrationFromSchemaNineteenKeepsEachRowAndAddsTwoEmptyTables()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(19)]);
        _database.Execute(FILL_SCHEMA_NINETEEN);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(20)]);

        SortedDictionary<string, string[]> after = StoreRows.Read(_database);
        Assert.Equal(20, _database.Scalar("PRAGMA user_version"));
        Assert.Empty(StoreRows.Changes(before, after));
        Assert.Equal(["restore_marker", "store_installation"], after.Keys.Except(before.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Empty(after["restore_marker"]);
        Assert.Empty(after["store_installation"]);
    }

    [Fact]
    public void TheStepRunsOnce()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(20)]);
        _database.Execute("INSERT INTO store_installation VALUES (1, 'installation-1');");

        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(20)]);

        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM store_installation"));
    }
}
