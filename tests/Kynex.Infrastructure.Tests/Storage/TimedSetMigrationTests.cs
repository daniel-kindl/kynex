using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>R24 (`IT`): the migration from schema 26 to 27 keeps each row, makes the rest default optional and adds the timed set tables.</summary>
public sealed class TimedSetMigrationTests : IDisposable
{
    private const string FILL_SCHEMA_TWENTY_SIX =
        "INSERT INTO custom_exercise VALUES ('c1', 'Sled push', 'weight-and-reps', 0);"
        + "INSERT INTO exercise_rest VALUES ('c1', 90);"
        + "INSERT INTO training_setting VALUES (1, 120);"
        + "INSERT INTO display_setting VALUES (1, 'lb', 'mi');"
        + "INSERT INTO workout_session VALUES ('s1', 'completed', 2, 'Felt strong', 60);"
        + "INSERT INTO session_active_period VALUES ('s1', 0, '2026-12-04T18:00:00.0000000+00:00', '2026-12-04T18:30:00.0000000+00:00');"
        + "INSERT INTO session_activity VALUES ('sa1', 's1', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, 60);"
        + "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc, warmup) VALUES ('w1', 'sa1', 0, '85', 6, NULL, '2026-12-04T18:08:00.0000000+00:00', 0);"
        + "INSERT INTO workout_session VALUES ('s2', 'active', 1, NULL, 60);"
        + "INSERT INTO session_active_period VALUES ('s2', 0, '2026-12-07T18:00:00.0000000+00:00', NULL);";

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public void TheMigrationFromSchemaTwentySixKeepsEachRowAndAddsTheTables()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(26)]);
        _database.Execute(FILL_SCHEMA_TWENTY_SIX);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(27)]);

        SortedDictionary<string, string[]> after = StoreRows.Read(_database);
        Assert.Equal(27, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(27, StoreSchema.Migrations[26].Version);
        foreach (string table in before.Keys.Except(["training_setting"], StringComparer.Ordinal))
        {
            Assert.Equal(before[table], after[table], StringComparer.Ordinal);
        }

        Assert.Equal(["1 | 120 | NULL"], after["training_setting"], StringComparer.Ordinal);
        Assert.Empty(after["exercise_timer"]);
        Assert.Empty(after["timed_set_marker"]);
    }

    [Fact]
    public void TheRestDefaultAndTheLeadInAreBothOptionalAfterTheMigration()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(26)]);
        _ = SqliteWorkoutStore.Open(_database.Path, _logger);

        _database.Execute("INSERT INTO training_setting (id, lead_in_seconds) VALUES (1, 5);");

        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM training_setting WHERE rest_seconds IS NULL AND lead_in_seconds = 5"));
    }

    [Theory]
    [InlineData("INSERT INTO training_setting (id, lead_in_seconds) VALUES (1, 4);")]
    [InlineData("INSERT INTO training_setting (id, rest_seconds) VALUES (1, 86401);")]
    [InlineData("INSERT INTO training_setting (id) VALUES (2);")]
    [InlineData("INSERT INTO exercise_timer VALUES ('c1', 2);")]
    [InlineData("INSERT INTO timed_set_marker VALUES ('missing', 'a', 1);")]
    public void TheNewTablesRefuseAValueOutsideTheirRules(string sql)
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger);

        _ = Assert.Throws<SqliteException>(() => _database.Execute(sql));
    }

    [Fact]
    public void ADeletedSessionTakesItsMarkerWithIt()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger);
        _database.Execute("INSERT INTO workout_session (id, state) VALUES ('s1', 'active'); INSERT INTO timed_set_marker VALUES ('s1', 'a1', 2);");

        _database.Execute("DELETE FROM workout_session WHERE id = 's1';");

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
    }
}
