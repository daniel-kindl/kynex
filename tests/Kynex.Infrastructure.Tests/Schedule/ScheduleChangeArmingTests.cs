using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// AC-023: a committed change of the schedule says when the user made it and which reminders it armed, so that an edit
/// never alerts for a time that passed before the edit, and an unrelated edit leaves a pending reminder alone.
/// </summary>
public sealed class ScheduleChangeArmingTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public ScheduleChangeArmingTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task EachCommittedChangeSaysWhenItWasMadeAndWhichRemindersItArmed()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _store.Routines().CreateAsync(routineId, "Legs", Cancel)).Outcome);
        Guid id = Guid.NewGuid();
        List<ScheduleChangedEventArgs> changes = [];
        schedule.Changed += (_, change) => changes.Add(change);

        _ = await schedule.AssignAsync(id, routineId, DayOfWeek.Saturday, Cancel);
        _ = await schedule.SetReminderTimeAsync(id, new TimeOnly(18, 0), Cancel);
        _ = await schedule.SetRemindersEnabledAsync(enabled: true, Cancel);
        _ = await schedule.SetRemindersEnabledAsync(enabled: false, Cancel);
        _ = await schedule.SkipAsync(id, new DateOnly(2026, 12, 5), Cancel);
        _clock.Advance(TimeSpan.FromMinutes(3));
        _ = await schedule.UnskipAsync(id, new DateOnly(2026, 12, 5), Cancel);
        _ = await schedule.MoveAsync(id, DayOfWeek.Sunday, Cancel);
        _ = await schedule.RemoveAsync(id, Cancel);

        Assert.Equal(
            [(false, null), (false, id), (true, null), (false, null), (false, null), (false, id), (false, id), (false, null)],
            changes.Select(static change => (change.ArmsAll, change.ArmedAssignmentId)));
        Assert.Equal([T0, T0, T0, T0, T0], changes.Take(5).Select(static change => change.ChangedAt));
        Assert.Equal([T0.AddMinutes(3), T0.AddMinutes(3), T0.AddMinutes(3)], changes.Skip(5).Select(static change => change.ChangedAt));
    }
}
