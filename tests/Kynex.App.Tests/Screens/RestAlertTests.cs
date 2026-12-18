using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R6: the end of a rest plays the timer alert once, while the active workout screen ticks. A skip and a rest that
/// ended while the screen did not tick play nothing.
/// </summary>
public sealed class RestAlertTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheEndOfARestThatCountsDownPlaysTheAlertOnce()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");

        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();
        Assert.Equal(0, _workspace.TimerAlert.Plays);

        // The rest of 90 s is over at 90 s.
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        Assert.Equal(1, _workspace.TimerAlert.Plays);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        Assert.Equal(1, _workspace.TimerAlert.Plays);
    }

    [Fact]
    public async Task ARestThatEndedWhileTheScreenDidNotTickPlaysNoAlert()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        active.Tick();

        _workspace.Clock.Advance(TimeSpan.FromMinutes(5));
        active.Tick();

        Assert.True(active.IsRestOver);
        Assert.Equal(0, _workspace.TimerAlert.Plays);
    }

    [Fact]
    public async Task ASkippedRestPlaysNoAlert()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();

        await active.SkipRestCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();

        Assert.Equal(0, _workspace.TimerAlert.Plays);
    }

    [Fact]
    public async Task ASkippedRestPlaysNoAlertWhenTheScreenCouldNotReadTheSessionAgain()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromSeconds(88));
        active.Tick();

        // The skip is stored, but the screen keeps the old session with the rest that counts down.
        _workspace.Sessions.FailFinds = true;
        await active.SkipRestCommand.ExecuteAsync();
        Assert.Null((await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel))!.Rest);
        for (int second = 0; second < 3; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            active.Tick();
        }

        Assert.Equal(0, _workspace.TimerAlert.Plays);
    }

    [Fact]
    public async Task ARestThatEndsWhileTheScreenReadsTheSessionAfterASkipPlaysNoAlert()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();

        // The skip is stored, and the read of the session after it waits while the old rest reaches zero.
        TaskCompletionSource read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldFind = read.Task;
        Task skip = active.SkipRestCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        read.SetResult();
        await skip.ConfigureAwait(true);

        Assert.Equal(0, _workspace.TimerAlert.Plays);
    }

    [Fact]
    public async Task ARestThatEndsWhileTheScreenReadsTheSessionAfterARefusedSkipPlaysTheAlert()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();

        // The store refuses the skip, and the read of the session after it waits while the rest reaches zero.
        _workspace.Sessions.FailUpdates = true;
        TaskCompletionSource read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldFind = read.Task;
        Task skip = active.SkipRestCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        read.SetResult();
        await skip.ConfigureAwait(true);

        Assert.Equal(1, _workspace.TimerAlert.Plays);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task ARestThatEndsWhileTheStoreWritesASkipPlaysTheAlertOnlyWhenTheStoreRefusesTheSkip(bool stored, int plays)
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();

        // The write of the skip waits while the rest reaches zero. Then the store stores or refuses it.
        TaskCompletionSource write = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldUpdate = write.Task;
        Task skip = active.SkipRestCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        _workspace.Sessions.FailUpdates = !stored;
        write.SetResult();
        await skip.ConfigureAwait(true);

        Assert.Equal(plays, _workspace.TimerAlert.Plays);
    }

    private static async Task CompleteAsync(ActiveWorkoutViewModel active, string weight, string reps)
    {
        active.Entry.WeightText = weight;
        active.Entry.RepsText = reps;
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(false);
        Assert.False(active.HasStatus, active.Status);
    }

    private async Task<ActiveWorkoutViewModel> StartWithAsync(Guid exercise)
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(exercise).ConfigureAwait(false);
        await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(false);
        return active;
    }
}
