using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>The header, the bottom bar, the rest strip and the workout sheet of the active workout in a headless window.</summary>
public sealed class ActiveWorkoutSheetViewTests : IDisposable
{
    private const double PRIMARY = 56;
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TheRestStripIsOneRowWithTheTimeTheBarAndThreeTargetsAndNoHeartRateChange()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);

            Button minus = UiTree.Find<Button>(window, UiTree.Text("SubtractRest"));
            Button plus = UiTree.Find<Button>(window, UiTree.Text("AddRest"));
            Button skip = UiTree.Find<Button>(window, UiTree.Text("SkipRest"));
            TextBlock time = UiTree.Find<TextBlock>(window, UiTree.Text("RestTitle") + " " + active.RestText);
            ProgressBar bar = UiTree.All<ProgressBar>(window).Single(static candidate => candidate.Classes.Contains("rest"));

            Button[] targets = [minus, plus, skip];
            Assert.All(targets, static button => Assert.True(button.Bounds.Width >= 48 && button.Bounds.Height >= 48));
            Assert.Equal(UiTree.Text("RestMinus15"), minus.Content);
            Assert.Equal(UiTree.Text("RestPlus15"), plus.Content);
            double row = Top(time, window);
            Assert.All(new Control[] { bar, minus, plus, skip }, control => Assert.True(Math.Abs(Top(control, window) + (control.Bounds.Height / 2) - (row + (time.Bounds.Height / 2))) < 24, "The rest strip has more than one row."));
            Assert.DoesNotContain(UiTree.All<TextBlock>(window), static block => block.Text?.Contains("since the set", StringComparison.Ordinal) == true);
        });
    }

    [Fact]
    public Task TheHeaderHasOnlyTheTimeAndTheHeartRate()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            Button pause = UiTree.Find<Button>(window, UiTree.Text("Pause"));
            ScrollViewer content = UiTree.All<ScrollViewer>(window).First();
            Point? contentTop = content.TranslatePoint(default, window);

            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Back")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Finish")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Discard")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("OpenSensors")));
            _ = Assert.NotNull(contentTop);
            Assert.True(Top(pause, window) > contentTop.Value.Y, "Pause is in the header.");
            Assert.All(UiTree.All<Button>(window).Where(button => Top(button, window) < contentTop.Value.Y), button => Assert.Fail($"The header has the button \"{UiTree.NameOf(button)}\"."));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ElapsedLabel") + " " + active.ElapsedText);
        });
    }

    [Fact]
    public Task PauseIsA56DpSquareLeftOfCompleteSetAndBecomesTheActionStyleWhenPaused()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            Button pause = UiTree.Find<Button>(window, UiTree.Text("Pause"));
            Button complete = CompleteSet(window);

            Assert.Equal((PRIMARY, PRIMARY), (pause.Bounds.Width, pause.Bounds.Height));
            Assert.True(Left(pause, window) + pause.Bounds.Width <= Left(complete, window));
            Assert.Equal(Top(pause, window), Top(complete, window), 1);
            Assert.True(complete.Bounds.Height >= PRIMARY);
            Assert.False(HasClass(pause, "primary"));
            Assert.Null(pause.FindAncestorOfType<ScrollViewer>());

            await UiTree.ClickAsync(pause).ConfigureAwait(true);

            Button resume = UiTree.Find<Button>(window, UiTree.Text("Resume"));
            Assert.Equal((PRIMARY, PRIMARY), (resume.Bounds.Width, resume.Bounds.Height));
            Assert.True(HasClass(resume, "primary"));
            Assert.True(UiTree.HasIcon(window, "IconPlay"));
            Assert.False(complete.IsEffectivelyEnabled);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("PausedBanner"));
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Active-paused");
        });
    }

    [Fact]
    public Task TheWorkoutSheetHoldsFinishAndTheRedDiscardAndTheWorkoutPageDoesNot()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await active.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Finish")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Discard")));
            Assert.False(active.IsSheetOpen);

            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);

            Assert.True(active.IsSheetOpen);
            Button finish = UiTree.Find<Button>(window, UiTree.Text("Finish"));
            Button discard = UiTree.Find<Button>(window, UiTree.Text("Discard"));
            Assert.False(HasClass(finish, "destructive"));
            Assert.False(HasClass(finish, "danger"));
            Assert.True(HasClass(discard, "destructive"));
            _ = UiTree.Find<Button>(window, UiTree.Text("AddExercise"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSensors"));
            Assert.Equal(2, UiTree.All<Button>(window).Count(static button => button.Classes.Contains("destructive") && button.DataContext is ActivityItem));
            _ = UiTree.Find<Button>(window, "Move Back squat down");
            Assert.Contains(UiTree.All<TextBlock>(window), block => string.Equals(UiTree.NameOf(block), UiTree.Text("DetailSets") + " 0", StringComparison.Ordinal));
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Active-sheet");
        });
    }

    [Fact]
    public Task ChoosingAnExerciseInTheSheetShowsItAndClosesTheSheet()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await active.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Show Back squat")).ConfigureAwait(true);

            Assert.False(active.IsSheetOpen);
            Assert.Equal("Back squat", active.Selected!.Name);
        });
    }

    [Fact]
    public Task TheSheetClosesWithAndroidBackAndTheScrim()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            Assert.True(active.HasOverlay);

            Assert.True(active.TryCloseOverlay());
            Assert.False(active.IsSheetOpen);
            Assert.False(active.HasOverlay);

            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            Button scrim = UiTree.All<Button>(window).Single(static button => button.Classes.Contains("scrim"));
            await UiTree.ClickAsync(scrim).ConfigureAwait(true);
            Assert.False(active.IsSheetOpen);
        });
    }

    [Fact]
    public Task AnEmptyWorkoutOpensTheSheetFromItsTitleToDiscard()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);

            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);

            Assert.True(active.IsSheetOpen);
            _ = UiTree.Find<Button>(window, UiTree.Text("Discard"));
            _ = UiTree.Find<Button>(window, UiTree.Text("Finish"));
        });
    }

    private static double Top(Control control, Window window)
    {
        return control.TranslatePoint(default, window)!.Value.Y;
    }

    private static double Left(Control control, Window window)
    {
        return control.TranslatePoint(default, window)!.Value.X;
    }

    private static bool HasClass(Control control, string name)
    {
        return control.Classes.Contains(name);
    }

    private static Button CompleteSet(Window window)
    {
        return UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> ShowWorkoutAsync(double width, double height)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active);
    }
}
