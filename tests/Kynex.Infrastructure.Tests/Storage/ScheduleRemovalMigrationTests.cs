using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// The oracle for the removal of the weekly schedule: a store at schema 21 with schedule rows and workout rows keeps
/// each workout row, each set, each heart rate entry and each routine, and loses only the schedule tables.
/// </summary>
public sealed class ScheduleRemovalMigrationTests : IDisposable
{
    private static readonly string[] s_scheduleTables = ["reminder_decision", "schedule_assignment", "schedule_setting", "schedule_skip"];

    /// <summary>One row or more in each table that the test checks, with synthetic values, in the layout of schema 21.</summary>
    private const string FILL_SCHEMA_TWENTY_ONE =
        "INSERT INTO custom_exercise VALUES ('c1', 'Sled push', 'weight-and-reps', 0);"
        + "INSERT INTO favorite_exercise VALUES ('c1');"
        + "INSERT INTO exercise_rest VALUES ('c1', 90);"
        + "INSERT INTO training_setting VALUES (1, 120);"
        + "INSERT INTO display_setting VALUES (1, 'lb', 'mi');"
        + "INSERT INTO heart_rate_sensor VALUES ('AA:BB', 'Strap');"
        + "INSERT INTO preferred_sensor VALUES (1, 'AA:BB');"
        + "INSERT INTO routine VALUES ('r1', 'Legs');"
        + "INSERT INTO routine VALUES ('r2', 'Pull');"
        + "INSERT INTO routine_activity VALUES ('ra1', 'r1', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, 60);"
        + "INSERT INTO routine_target VALUES ('ra1', 0, '80', 8, NULL);"
        + "INSERT INTO routine_cardio VALUES ('rc1', 'r1', 1, 'running');"
        + "INSERT INTO schedule_assignment VALUES ('a1', 'r1', 1, 420);"
        + "INSERT INTO schedule_assignment VALUES ('a2', 'r2', 4, NULL);"
        + "INSERT INTO schedule_skip VALUES ('a1', '2026-12-07');"
        + "INSERT INTO schedule_setting VALUES (1, 1);"
        + "INSERT INTO reminder_decision VALUES ('a1', '2026-11-30', 'shown', '2026-11-30T07:00:00.0000000+00:00');"
        + "INSERT INTO workout_session VALUES ('s1', 'completed', 2, 'Felt strong', 60);"
        + "INSERT INTO session_active_period VALUES ('s1', 0, '2026-12-04T18:00:00.0000000+00:00', '2026-12-04T18:30:00.0000000+00:00');"
        + "INSERT INTO session_activity VALUES ('sa1', 's1', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, 60);"
        + "INSERT INTO session_target VALUES ('sa1', 0, '80', 8, NULL);"
        + "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc, warmup) VALUES ('w1', 'sa1', 0, '40', 10, NULL, '2026-12-04T18:05:00.0000000+00:00', 1);"
        + "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc, warmup) VALUES ('w2', 'sa1', 1, '85', 6, NULL, '2026-12-04T18:08:00.0000000+00:00', 0);"
        + "INSERT INTO session_cardio VALUES ('sc1', 's1', 1, 'running', 5000, NULL, 150, 170, '2026-12-04T18:10:00.0000000+00:00', '2026-12-04T18:25:00.0000000+00:00');"
        + "INSERT INTO heart_rate_entry VALUES ('s1', 1, 'sample', 'AA:BB', '2026-12-04T18:01:00.0000000+00:00', 600000000, 140, 'detected');"
        + "INSERT INTO heart_rate_entry VALUES ('s1', 2, 'stopped', 'AA:BB', '2026-12-04T18:02:00.0000000+00:00', 1200000000, NULL, NULL);"
        + "INSERT INTO workout_session VALUES ('s2', 'completed', 1, NULL, -300);"
        + "INSERT INTO session_active_period VALUES ('s2', 0, '2026-12-06T18:00:00.0000000+00:00', '2026-12-06T18:40:00.0000000+00:00');"
        + "INSERT INTO session_activity VALUES ('sa2', 's2', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, NULL);"
        + "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc, warmup) VALUES ('w3', 'sa2', 0, '90', 5, NULL, '2026-12-06T18:10:00.0000000+00:00', 0);"
        + "INSERT INTO workout_session VALUES ('s3', 'active', 1, NULL, 60);"
        + "INSERT INTO session_active_period VALUES ('s3', 0, '2026-12-07T18:00:00.0000000+00:00', NULL);"
        + "INSERT INTO workout_tombstone VALUES ('s0', 2, '2026-12-03T10:00:00.0000000+00:00');";

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public void TheMigrationFromSchemaTwentyOneKeepsEachWorkoutRowAndDropsTheScheduleTables()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(21)]);
        _database.Execute(FILL_SCHEMA_TWENTY_ONE);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);
        Assert.Equal(s_scheduleTables, before.Keys.Intersect(s_scheduleTables, StringComparer.Ordinal).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.All(s_scheduleTables, table => Assert.NotEmpty(before[table]));

        // Migration 22 removes the schedule. Later migrations add columns and tables, which the full-row comparison below would count as changes.
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(22)]);

        SortedDictionary<string, string[]> after = StoreRows.Read(_database);
        Assert.Equal(22, _database.Scalar("PRAGMA user_version"));
        Assert.Empty(after.Keys.Intersect(s_scheduleTables, StringComparer.Ordinal));
        foreach (string table in before.Keys.Except(s_scheduleTables, StringComparer.Ordinal))
        {
            Assert.Equal(before[table], after[table], StringComparer.Ordinal);
        }

        Assert.Equal(before.Keys.Except(s_scheduleTables, StringComparer.Ordinal), after.Keys, StringComparer.Ordinal);
        Assert.Equal(3, _database.Scalar("SELECT count(*) FROM workout_session"));
        Assert.Equal(3, _database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM heart_rate_entry"));
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM routine"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM session_cardio"));
    }

    [Fact]
    public void TheMigrationFromSchemaTwentyOneToTheLatestKeepsEachWorkoutRow()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(21)]);
        _database.Execute(FILL_SCHEMA_TWENTY_ONE);
        long sessions = _database.Scalar("SELECT count(*) FROM workout_session");
        long sets = _database.Scalar("SELECT count(*) FROM working_set");
        long entries = _database.Scalar("SELECT count(*) FROM heart_rate_entry");

        _ = SqliteWorkoutStore.Open(_database.Path, _logger);

        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(sessions, _database.Scalar("SELECT count(*) FROM workout_session"));
        Assert.Equal(sets, _database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Equal(entries, _database.Scalar("SELECT count(*) FROM heart_rate_entry"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set WHERE rest_seconds IS NOT NULL"));
    }
}
