using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R24 (view): the ring replaces the duration stepper, Stop is the primary action with the name of the set, and the states have names a screen reader can read.</summary>
public sealed class ActiveTimedSetViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.25, 90)]
    [InlineData(0.5, 180)]
    [InlineData(1, 360)]
    [InlineData(1.7, 360)]
    [InlineData(-0.3, 0)]
    [InlineData(double.NaN, 0)]
    public void TheArcSweepsFromTheTopInProportionToTheTimeThatPassed(double progress, double degrees)
    {
        Assert.Equal(degrees, CountdownRing.SweepDegrees(progress), precision: 6);
    }

    [Fact]
    public Task TheLeadInShowsTheRingWithCancelAsThePrimaryAction()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            _ = UiTree.Find<TextBox>(window, UiTree.Text("LabelDuration"));
            Assert.DoesNotContain(UiTree.All<CountdownRing>(window), static ring => ring.IsEffectivelyVisible);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(active.Timed.IsLeadIn);
            CountdownRing ring = UiTree.All<CountdownRing>(window).Single(static candidate => candidate.IsEffectivelyVisible);
            Assert.Equal(220, ring.Bounds.Width, 1);
            Assert.Equal(220, ring.Bounds.Height, 1);
            Assert.Equal(0, ring.Progress);
            Assert.True(HasNamed(window, "Starts in 3 seconds"));
            _ = UiTree.Find<Button>(window, "Cancel set 1");
            Assert.False(UiTree.Has<TextBox>(window, UiTree.Text("LabelDuration")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-timed-leadin-320x640-100");
        });
    }

    [Fact]
    public Task TheRunShowsTheTimeLeftInTheRingAndStopWithTheNameOfTheSet()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await AdvanceAsync(active, 3 + 4).ConfigureAwait(true);

            CountdownRing ring = UiTree.All<CountdownRing>(window).Single(static candidate => candidate.IsEffectivelyVisible);
            Assert.Equal(0.4, ring.Progress, precision: 3);
            Assert.True(HasNamed(window, "6 seconds left"));
            _ = UiTree.Find<TextBlock>(window, "0:06");
            _ = UiTree.Find<Button>(window, "Stop set 1");
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("CompleteSet")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-timed-running-320x640-100");
        });
    }

    [Fact]
    public Task TheOvertimeFillsTheRingAndCountsUpInTheWarningColor()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.Services.TimedSets.SetOvertimeAsync(BuiltInIds.Of("plank"), countsOn: true, TestWorkspace.Cancel).ConfigureAwait(true);
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await AdvanceAsync(active, 3 + 10 + 12).ConfigureAwait(true);

            CountdownRing ring = UiTree.All<CountdownRing>(window).Single(static candidate => candidate.IsEffectivelyVisible);
            Assert.Equal(1, ring.Progress);
            Assert.Same(Application.Current!.FindResource("WarningBrush"), ring.Fill);
            Assert.True(HasNamed(window, "12 seconds over"));
            _ = UiTree.Find<TextBlock>(window, "+0:12");
            _ = UiTree.Find<TextBlock>(window, "0:22 held");
            _ = UiTree.Find<Button>(window, "Stop set 1");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-timed-overtime-320x640-100");
        });
    }

    [Fact]
    public Task TheRingKeepsTheTargetRulesAtTheLargestTextAndInLandscape()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(914, 411).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await AdvanceAsync(active, 3 + 2).ConfigureAwait(true);

            CountdownRing ring = UiTree.All<CountdownRing>(window).Single(static candidate => candidate.IsEffectivelyVisible);
            Point? origin = ring.TranslatePoint(new Point(ring.Bounds.Width / 2, 0), window);
            _ = Assert.NotNull(origin);
            Assert.True(origin.Value.X < window.Width / 2, "The ring is in the left pane.");
            Assert.Equal(168, ring.Bounds.Width);
            Point? ringBottom = ring.TranslatePoint(new Point(0, ring.Bounds.Height), window);
            Button stop = UiTree.Find<Button>(window, "Stop set 1");
            Point? stopTop = stop.TranslatePoint(new Point(0, 0), window);
            _ = Assert.NotNull(ringBottom);
            _ = Assert.NotNull(stopTop);
            Assert.True(ringBottom.Value.Y <= stopTop.Value.Y, "The running ring scrolls into view above the bottom bar.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-timed-running-914x411-100");
        });
    }

    [Fact]
    public Task TheRingKeepsTheTargetRulesAtTheLargestText()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640, textScale: 2).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await AdvanceAsync(active, 3 + 2).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    [Fact]
    public Task AStrengthExerciseShowsNoRingAndTheCompleteSetButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.DoesNotContain(UiTree.All<CountdownRing>(window), static ring => ring.IsEffectivelyVisible);
            _ = UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
            Assert.DoesNotContain(UiTree.All<Button>(window), static button => button.IsEffectivelyVisible && (UiTree.NameOf(button) ?? string.Empty).StartsWith("Start set", StringComparison.Ordinal));
        });
    }

    [Fact]
    public Task ATimedSetThatTheProcessLostShowsTheMessageWithADismissButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            window.Close();
            _workspace.Restart();

            (Window reopened, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(reopened, UiTree.Text("ResumeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel again = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            Assert.Equal(active.SessionId, again.SessionId);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(reopened, "Set 1 was not saved");
            Assert.Empty(TargetAudit.Run(reopened));
            UiTree.Capture(reopened, "Active-timed-not-saved-320x640-100");
            await UiTree.ClickAsync(UiTree.Find<Button>(reopened, UiTree.Text("TimedDismiss"))).ConfigureAwait(true);
            Assert.False(UiTree.Has<TextBlock>(reopened, "Set 1 was not saved"));
        });
    }

    [Fact]
    public Task SettingsStepsTheGetReadyTimeThroughItsChoices()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, height: 1100).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsLeadIn"));
            _ = UiTree.Find<TextBlock>(window, "3 s");
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsTimerAlerts"));
            ToggleButton sound = UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertSoundAndVibration"));
            Assert.True(sound.IsChecked);
            Assert.False(UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertVibration")).IsChecked);
            UiTree.Capture(window, "Settings-training");
            await UiTree.ClickAsync(UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertVibration"))).ConfigureAwait(true);
            Assert.True(UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertVibration")).IsChecked);
            Assert.False(sound.IsChecked);
            await UiTree.ClickAsync(UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertOff"))).ConfigureAwait(true);
            Assert.Equal(TimerAlertMode.Off, await _workspace.Services.Settings.GetTimerAlertAsync(TestWorkspace.Cancel).ConfigureAwait(true));
            await UiTree.ClickAsync(UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertOff"))).ConfigureAwait(true);
            Assert.True(UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertOff")).IsChecked, "a second tap keeps the choice");
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("IncreaseLeadIn"))).ConfigureAwait(true);
            _ = UiTree.Find<TextBlock>(window, "5 s");
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("IncreaseLeadIn"))).ConfigureAwait(true);
            _ = UiTree.Find<TextBlock>(window, "10 s");
            await UiTree.WaitAsync().ConfigureAwait(true);
            Button more = UiTree.Find<Button>(window, UiTree.Text("IncreaseLeadIn"));
            Assert.False(more.Command!.CanExecute(parameter: null), "command");
            Assert.False(more.IsEffectivelyEnabled, "button");
            Assert.Equal(TimeSpan.FromSeconds(10), await _workspace.Services.Settings.GetLeadInAsync(TestWorkspace.Cancel).ConfigureAwait(true));
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("DecreaseLeadIn"))).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("DecreaseLeadIn"))).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("DecreaseLeadIn"))).ConfigureAwait(true);
            _ = UiTree.Find<TextBlock>(window, "0 s");
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.False(UiTree.Find<Button>(window, UiTree.Text("DecreaseLeadIn")).IsEffectivelyEnabled);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    [Fact]
    public Task TheWarmUpToggleIsOffWhileTheTimerRuns()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            Assert.True(UiTree.Find<ToggleButton>(window, UiTree.Text("WarmUpSet")).IsEffectivelyEnabled);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await AdvanceAsync(active, 3 + 2).ConfigureAwait(true);

            Assert.False(UiTree.Find<ToggleButton>(window, UiTree.Text("WarmUpSet")).IsEffectivelyEnabled);
        });
    }

    [Fact]
    public Task StartIsEnabledOnTheScreenAfterTheSetSavedAtTheTarget()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowTimedAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Start set 1 · 0:10")).ConfigureAwait(true);
            await AdvanceAsync(active, 3 + 10).ConfigureAwait(true);
            for (int attempt = 0; attempt < 200 && !active.Timed.IsIdle; attempt++)
            {
                await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
            }

            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(UiTree.Find<Button>(window, "Start set 2 · 0:10").IsEffectivelyEnabled);
        });
    }

    private static bool HasNamed(Window window, string name)
    {
        return UiTree.All<Control>(window).Any(control => control.IsEffectivelyVisible && string.Equals(UiTree.NameOf(control), name, StringComparison.Ordinal));
    }

    private async Task AdvanceAsync(ActiveWorkoutViewModel active, int seconds)
    {
        for (int second = 0; second < seconds; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            active.Tick();
        }

        await UiTree.WaitAsync().ConfigureAwait(true);
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> ShowTimedAsync(double width, double height, double textScale = 1)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(BuiltInIds.Of("plank")).ConfigureAwait(true);
        active.Entry.DurationText = "0:10";
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active);
    }
}
