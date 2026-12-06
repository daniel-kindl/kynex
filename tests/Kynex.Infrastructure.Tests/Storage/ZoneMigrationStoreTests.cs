using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// Schema step 17 (`IT`): the migration from schema 16 keeps each row of each table. It only adds the warm-up mark,
/// with the value 0, to each set, and the two empty zone tables.
/// </summary>
public sealed class ZoneMigrationStoreTests : IDisposable
{
    /// <summary>One row or more in each table of schema 16, with synthetic values.</summary>
    private const string FILL_SCHEMA_SIXTEEN =
        "INSERT INTO custom_exercise VALUES ('c1', 'Sled push', 'weight-and-reps', 0);"
        + "INSERT INTO favorite_exercise VALUES ('c1');"
        + "INSERT INTO exercise_rest VALUES ('c1', 90);"
        + "INSERT INTO training_setting VALUES (1, 120);"
        + "INSERT INTO display_setting VALUES (1, 'lb', 'mi');"
        + "INSERT INTO heart_rate_sensor VALUES ('AA:BB', 'Strap');"
        + "INSERT INTO preferred_sensor VALUES (1, 'AA:BB');"
        + "INSERT INTO routine VALUES ('r1', 'Legs');"
        + "INSERT INTO routine_activity VALUES ('ra1', 'r1', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, 60);"
        + "INSERT INTO routine_target VALUES ('ra1', 0, '80', 8, NULL);"
        + "INSERT INTO schedule_assignment VALUES ('a1', 'r1', 1, 420);"
        + "INSERT INTO schedule_skip VALUES ('a1', '2026-12-07');"
        + "INSERT INTO schedule_setting VALUES (1, 1);"
        + "INSERT INTO reminder_decision VALUES ('a1', '2026-11-30', 'shown', '2026-11-30T07:00:00.0000000+00:00');"
        + "INSERT INTO workout_session VALUES ('s1', 'completed', 2, 'Felt strong', 60);"
        + "INSERT INTO session_active_period VALUES ('s1', 0, '2026-12-04T18:00:00.0000000+00:00', '2026-12-04T18:30:00.0000000+00:00');"
        + "INSERT INTO session_activity VALUES ('sa1', 's1', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, 60);"
        + "INSERT INTO session_target VALUES ('sa1', 0, '80', 8, NULL);"
        + "INSERT INTO working_set VALUES ('w1', 'sa1', 0, '80', 8, NULL, '2026-12-04T18:05:00.0000000+00:00');"
        + "INSERT INTO working_set VALUES ('w2', 'sa1', 1, '85', 6, NULL, '2026-12-04T18:08:00.0000000+00:00');"
        + "INSERT INTO session_cardio VALUES ('sc1', 's1', 1, 'running', 5000, NULL, 150, 170, '2026-12-04T18:10:00.0000000+00:00', '2026-12-04T18:25:00.0000000+00:00');"
        + "INSERT INTO heart_rate_entry VALUES ('s1', 1, 'sample', 'AA:BB', '2026-12-04T18:01:00.0000000+00:00', 600000000, 140, 'detected');"
        + "INSERT INTO workout_session VALUES ('s2', 'active', 1, NULL, 60);"
        + "INSERT INTO session_active_period VALUES ('s2', 0, '2026-12-05T18:00:00.0000000+00:00', NULL);"
        + "INSERT INTO session_activity VALUES ('sa2', 's2', 0, 'Sled push', 'weight-and-reps', 'c1', NULL, NULL);"
        + "INSERT INTO session_rest VALUES ('s2', 'sa2', '2026-12-05T18:02:00.0000000+00:00', 90);"
        + "INSERT INTO workout_tombstone VALUES ('s0', 2, '2026-12-03T10:00:00.0000000+00:00');";

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public void TheMigrationFromSchemaSixteenKeepsEachRowAndOnlyAddsTheWarmUpMarkToEachSet()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(16)]);
        _database.Execute(FILL_SCHEMA_SIXTEEN);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);
        Assert.All(before, static table => Assert.NotEmpty(table.Value));

        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(17)]);

        SortedDictionary<string, string[]> after = StoreRows.Read(_database);
        Assert.Equal(17, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(
            [
                .. before["working_set"].Select(static row => "- working_set: " + row),
                .. before["working_set"].Select(static row => "+ working_set: " + row + " | 0"),
            ],
            StoreRows.Changes(before, after),
            StringComparer.Ordinal);
        Assert.Equal(["heart_rate_zone_setting", "session_zone_view"], after.Keys.Except(before.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Empty(after["heart_rate_zone_setting"]);
        Assert.Empty(after["session_zone_view"]);
    }
}
