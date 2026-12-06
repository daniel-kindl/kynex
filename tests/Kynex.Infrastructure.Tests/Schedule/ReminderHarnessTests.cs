using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// The harness must give a test a quiet start. A schedule change checks the reminders in the background, and a test must
/// not see that check run during the test (issue 68).
/// </summary>
public sealed class ReminderHarnessTests : IDisposable
{
    private readonly ReminderHarness _harness = new();

    public void Dispose()
    {
        _harness.Dispose();
    }

    [Fact]
    public async Task ArrangeReturnsAfterTheChecksOfTheThreeChangesEnded()
    {
        (ScheduleCommands schedule, _) = _harness.Process();

        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));

        Assert.Equal(3, _harness.Listener.Scheduled.Count(static scheduled => scheduled.Trigger == ReminderTrigger.Edited));
    }

    [Fact]
    public async Task ACheckOfASecondProcessIsTheLastOneThatTheListenerSees()
    {
        (ScheduleCommands schedule, _) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        (_, ReminderCoordinator second) = _harness.Process();

        await second.CheckAsync(ReminderTrigger.Launch, TestContext.Current.CancellationToken);

        Assert.Equal(ReminderTrigger.Launch, _harness.Listener.Scheduled[^1].Trigger);
    }
}
