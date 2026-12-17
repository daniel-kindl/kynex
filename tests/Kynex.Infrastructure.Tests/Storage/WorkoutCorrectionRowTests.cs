using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// AC-011 (`IT`) for each kind of correction: before and after fixtures of each table show that a correction changes
/// only rows of the corrected workout, only in the tables that the kind names, and never the heart rate ledger or the
/// other workout of the same day.
/// </summary>
public sealed class WorkoutCorrectionRowTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan s_prague = TimeSpan.FromHours(1);

    private readonly TemporaryDatabase _database = new();
    private readonly ManualTimeProvider _clock = new(T0) { Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Prague", s_prague, "Prague", "Prague") };
    private readonly TestStore _store;
    private readonly Guid _newActivity = Guid.NewGuid();
    private readonly Guid _newSet = Guid.NewGuid();

    public WorkoutCorrectionRowTests()
    {
        _store = new TestStore(_database, new CollectingLogger<SqliteWorkoutStore>(), _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Theory]
    [InlineData("notes", "workout_session")]
    [InlineData("times", "session_active_period,session_cardio,working_set,workout_session")]
    [InlineData("add-activity", "session_activity,workout_session")]
    [InlineData("add-cardio-activity", "session_cardio,workout_session")]
    [InlineData("remove-activity", "session_activity,session_cardio,session_target,working_set,workout_session")]
    [InlineData("move-activity", "session_activity,session_cardio,workout_session")]
    [InlineData("add-set", "working_set,workout_session")]
    [InlineData("set-values", "working_set,workout_session")]
    [InlineData("remove-set", "working_set,workout_session")]
    [InlineData("cardio", "session_cardio,workout_session")]
    public async Task ACorrectionChangesOnlyRowsOfItsWorkoutInTheTablesOfItsKind(string kind, string tables)
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await CorrectAsync(kind, workouts);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        string[] changes = StoreRows.Changes(before, StoreRows.Read(_database));
        string changedTables = string.Join(',', changes.Select(static change => change[2..change.IndexOf(':', StringComparison.Ordinal)]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.Equal(tables, changedTables);
        string[] owned = [.. new[] { workouts.Evening, workouts.SquatActivity, workouts.Run, workouts.FirstSet, workouts.SecondSet, _newActivity, _newSet }.Select(static id => id.ToString())];
        Assert.All(changes, change => Assert.Contains(owned, id => change.Contains(id, StringComparison.Ordinal)));
        Assert.DoesNotContain(changes, change => change.Contains(workouts.Morning.ToString(), StringComparison.Ordinal));
        Assert.Equal("- workout_session,+ workout_session", string.Join(',', changes.Where(static change => change.Contains(" workout_session: ", StringComparison.Ordinal)).Select(static change => change[..17])));
        Assert.Contains(changes, change => change.StartsWith("+ workout_session: " + workouts.Evening, StringComparison.Ordinal) && change.Contains(" | 2 | ", StringComparison.Ordinal));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<SessionCommandResult> CorrectAsync(string kind, TwoWorkouts workouts)
    {
        WorkoutCorrectionCommands corrections = _store.Sessions().Corrections;
        Guid evening = workouts.Evening;
        DateTimeOffset start = (await _store.Sessions().FindAsync(evening, Cancel).ConfigureAwait(false))!.StartedAt!.Value.ToOffset(s_prague).AddDays(-1);
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(150, out HeartRateBpm? average));
        return kind switch
        {
            "notes" => await corrections.ReplaceNotesAsync(evening, "Felt strong", Cancel).ConfigureAwait(false),
            "times" => await corrections.MoveTimesAsync(evening, start, start.AddMinutes(50), Cancel).ConfigureAwait(false),
            "add-activity" => await corrections.AddActivityAsync(evening, _newActivity, TwoWorkouts.Bench, Cancel).ConfigureAwait(false),
            "add-cardio-activity" => await corrections.AddCardioActivityAsync(evening, _newActivity, CardioType.Walking, Cancel).ConfigureAwait(false),
            "remove-activity" => await corrections.RemoveActivityAsync(evening, workouts.SquatActivity, Cancel).ConfigureAwait(false),
            "move-activity" => await corrections.MoveActivityAsync(evening, workouts.Run, 0, Cancel).ConfigureAwait(false),
            "add-set" => await corrections.AddSetAsync(evening, workouts.SquatActivity, _newSet, Measurements.Lift(80m, 3), Cancel).ConfigureAwait(false),
            "set-values" => await corrections.CorrectSetAsync(evening, workouts.SecondSet, Measurements.Lift(90m, 5), Cancel).ConfigureAwait(false),
            "remove-set" => await corrections.RemoveSetAsync(evening, workouts.FirstSet, Cancel).ConfigureAwait(false),
            "cardio" => await corrections.RecordCardioAsync(evening, workouts.Run, distance: null, resistance: null, average, peakHeartRate: null, Cancel).ConfigureAwait(false),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, message: null),
        };
    }
}
