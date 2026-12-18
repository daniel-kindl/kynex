using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// J6 and R14: after the process ended, the next launch offers Resume, Finish and Discard for the unfinished
/// workout, keeps the recorded samples and shows the missing interval as a gap. A pause from the notification shows in
/// the app, and finish always needs a confirmation in the app.
/// </summary>
public sealed class RecoveryScreenTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AfterTheProcessEndedTrainOffersResumeFinishAndDiscardAndNamesWhenRecordingStopped()
    {
        _ = await RecordThenEndTheProcessAsync();

        (TrainViewModel home, Navigator navigator) = await LaunchAsync();

        Assert.True(home.HasOpenWorkout);
        Assert.True(home.IsRecovering);
        string stoppedAt = Context(navigator).Formatter.TimeOfDay(TestWorkspace.T0.AddSeconds(1), TimeZoneInfo.Utc);
        Assert.Equal($"Kynex stopped recording at {stoppedAt}.", home.RecoveryText);
        Assert.True(home.ResumeCommand.CanExecute(parameter: null));
        Assert.True(home.FinishCommand.CanExecute(parameter: null));
        Assert.True(home.DiscardCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task TrainReadsTheZoneOfTheDeviceEachTimeItShows()
    {
        _ = await RecordThenEndTheProcessAsync();
        (TrainViewModel _, Navigator navigator) = await LaunchAsync();

        _workspace.Clock.Zone = TestZones.Bratislava;
        await navigator.ShowTabAsync(Tab.Train);

        TrainViewModel home = Assert.IsType<TrainViewModel>(navigator.Current);
        string stoppedAt = Context(navigator).Formatter.TimeOfDay(TestWorkspace.T0.AddSeconds(1), TestZones.Bratislava);
        Assert.Equal("19:00", stoppedAt);
        Assert.Equal($"Kynex stopped recording at {stoppedAt}.", home.RecoveryText);
    }

    [Fact]
    public async Task AnUnfinishedWorkoutWithNoHeartRateStillOffersRecovery()
    {
        (ActiveWorkoutViewModel _, Navigator _) = await StartFreeAsync();
        _workspace.Restart();

        (TrainViewModel home, Navigator _) = await LaunchAsync();

        Assert.True(home.IsRecovering);
        Assert.Equal("[RecoveryStopped]", home.RecoveryText);
    }

    [Fact]
    public async Task TrainDuringARecordingShowsTheOpenWorkoutWithNoRecovery()
    {
        (ActiveWorkoutViewModel _, Navigator navigator) = await StartFreeAsync();

        Assert.True(await navigator.GoBackAsync());
        TrainViewModel home = Assert.IsType<TrainViewModel>(navigator.Current);

        Assert.True(home.HasOpenWorkout);
        Assert.False(home.IsRecovering);
    }

    [Fact]
    public async Task FinishOnTrainOpensTheWorkoutWithTheFinishQuestionAndOnlyTheConfirmationFinishes()
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();

        await home.FinishCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.Equal("[FinishTitle]", active.Confirmation!.Title);
        Assert.Equal(WorkoutSessionState.Active, (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!.State);
        await active.Confirmation.ConfirmCommand.ExecuteAsync();
        Assert.Equal(WorkoutSessionState.Completed, (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!.State);

        // The recording did not start again: the ledger ends with the interruption and the stop, with no new link.
        HeartRateEntry[] ledger = [.. await LedgerAsync(sessionId)];
        Assert.Equal(
            [HeartRateEntryKind.Sample, HeartRateEntryKind.Interrupted, HeartRateEntryKind.Stopped],
            ledger.Skip(ledger.Length - 3).Select(static entry => entry.Kind));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheQuestionFromTrainRecordsNothingBeforeTheAnswer(bool finish)
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        int before = (await LedgerAsync(sessionId)).Count;
        int shownBefore = _workspace.Notifications.Shown.Count;
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();

        await (finish ? home.FinishCommand : home.DiscardCommand).ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.NotNull(active.Confirmation);
        Assert.Equal(before, (await LedgerAsync(sessionId)).Count);
        Assert.Null(_workspace.Services.Recording.SessionId);
        Assert.Equal(shownBefore, _workspace.Notifications.Shown.Count);
    }

    [Fact]
    public async Task DiscardOnTrainOpensTheWorkoutWithTheDiscardQuestion()
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();

        await home.DiscardCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.Equal("[DiscardTitle]", active.Confirmation!.Title);
        Assert.True(active.Confirmation.IsDestructive);
        await active.Confirmation.CancelCommand.ExecuteAsync();
        Assert.Equal(WorkoutSessionState.Active, (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!.State);
    }

    [Fact]
    public async Task CancelOnTheQuestionFromTrainRecordsTheWorkoutAgainAndShowsTheGap()
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();
        await home.DiscardCommand.ExecuteAsync();
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);

        await active.Confirmation!.CancelCommand.ExecuteAsync();

        Assert.Equal(sessionId, _workspace.Services.Recording.SessionId);
        Assert.Contains(await LedgerAsync(sessionId), static entry => entry.Kind == HeartRateEntryKind.Interrupted);
        _ = Assert.Single(active.Recording.Gaps);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnEndFromTrainThatTheStoreRefusesShowsTheGapAtOnce(bool finish)
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();
        await (finish ? home.FinishCommand : home.DiscardCommand).ExecuteAsync();
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.Empty(active.Recording.Gaps);
        _workspace.Sessions.FailUpdates = true;

        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal(WorkoutSessionState.Active, (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!.State);
        Assert.Equal(sessionId, _workspace.Services.Recording.SessionId);
        _ = Assert.Single(active.Recording.Gaps);
    }

    [Fact]
    public async Task BackOnTheQuestionFromTrainRecordsTheWorkoutAgain()
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();
        await home.FinishCommand.ExecuteAsync();

        Assert.True(await navigator.GoBackAsync());
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.Null(active.Confirmation);
        Assert.Equal(sessionId, _workspace.Services.Recording.SessionId);
    }

    [Fact]
    public async Task ResumeKeepsTheSamplesAndShowsTheGapFromTheLastEntryToTheResume()
    {
        Guid sessionId = await RecordThenEndTheProcessAsync();
        (TrainViewModel home, Navigator navigator) = await LaunchAsync();

        await home.ResumeCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        ScreenContext context = Context(navigator);
        string from = context.Formatter.TimeOfDay(TestWorkspace.T0.AddSeconds(1), TimeZoneInfo.Utc);
        string to = context.Formatter.TimeOfDay(TestWorkspace.T0.AddMinutes(10).AddSeconds(1), TimeZoneInfo.Utc);
        Assert.Equal([$"No heart rate from {from} to {to}. Kynex was not recording."], active.Recording.Gaps);
        Assert.True(active.Recording.HasGaps);
        Assert.Equal(120, (await LedgerAsync(sessionId)).Single(static entry => entry.Kind == HeartRateEntryKind.Sample).BeatsPerMinute);
    }

    [Fact]
    public async Task AWorkoutWithNoInterruptionShowsNoGap()
    {
        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync();

        Assert.Empty(active.Recording.Gaps);
        Assert.False(active.Recording.HasGaps);
    }

    [Fact]
    public async Task APauseAndAResumeFromTheNotificationShowInTheOpenWorkout()
    {
        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync();
        Assert.False(active.Recording.HasOutsideChange);

        // The recording service calls the same command as the UI.
        _ = await _workspace.Services.Sessions.PauseAsync(active.SessionId, TestWorkspace.Cancel);
        Assert.True(active.Recording.HasOutsideChange);
        await active.ApplyOutsideChangeAsync();
        Assert.True(active.IsPaused);
        Assert.False(active.Recording.HasOutsideChange);

        _ = await _workspace.Services.Sessions.ResumeAsync(active.SessionId, TestWorkspace.Cancel);
        await active.ApplyOutsideChangeAsync();
        Assert.True(active.IsActive);
    }

    [Fact]
    public async Task AChangeFromTheScreenItselfIsNoOutsideChange()
    {
        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync();

        await active.PauseCommand.ExecuteAsync();

        Assert.True(active.IsPaused);
        Assert.False(active.Recording.HasOutsideChange);
    }

    [Fact]
    public async Task BlockedNotificationsShowOneLineAndTheWorkoutGoesOn()
    {
        _workspace.Notifications.IsBlocked = true;

        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync();

        Assert.True(active.Recording.IsNotificationBlocked);
        Assert.True(active.IsActive);
        Assert.True(active.PauseCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task TheLineGoesAndTheNotificationShowsWhenTheUserAllowsNotifications()
    {
        _workspace.Notifications.IsBlocked = true;
        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync();

        int shown = _workspace.Notifications.Shown.Count;
        _workspace.Notifications.IsBlocked = false;
        active.Tick();
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.False(active.Recording.IsNotificationBlocked);
        Assert.Equal(WorkoutSessionState.Active, Assert.Single(_workspace.Notifications.Shown.Skip(shown)));
    }

    [Fact]
    public async Task AllowedNotificationsShowNoLine()
    {
        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync();

        Assert.False(active.Recording.IsNotificationBlocked);
    }

    /// <summary>Records one sample, then ends the process with no stop, as Android does when it kills the app.</summary>
    /// <returns>The open session.</returns>
    private async Task<Guid> RecordThenEndTheProcessAsync()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(false);
        (ActiveWorkoutViewModel active, Navigator _) = await StartFreeAsync().ConfigureAwait(false);
        await _workspace.ConnectAsync().ConfigureAwait(false);
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        _workspace.HeartRateSource.LastAttempt.Notify(0x06, 120);
        await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(false);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(10));
        _workspace.Restart();
        return active.SessionId;
    }

    private async Task<(TrainViewModel Train, Navigator Navigator)> LaunchAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(Context(navigator)).ConfigureAwait(false);
        return (Assert.IsType<TrainViewModel>(navigator.Current), navigator);
    }

    private async Task<(ActiveWorkoutViewModel Active, Navigator Navigator)> StartFreeAsync()
    {
        (TrainViewModel home, Navigator navigator) = await LaunchAsync().ConfigureAwait(false);
        await home.StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return (Assert.IsType<ActiveWorkoutViewModel>(navigator.Current), navigator);
    }

    private ScreenContext Context(Navigator navigator)
    {
        return _workspace.Context(navigator);
    }

    private Task<System.Collections.Generic.IReadOnlyList<HeartRateEntry>> LedgerAsync(Guid sessionId)
    {
        return _workspace.HeartRateStore.ReadAsync(sessionId, TestWorkspace.Cancel);
    }
}
