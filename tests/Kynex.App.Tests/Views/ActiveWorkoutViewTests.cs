using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>The active workout screen in a headless window.</summary>
public sealed class ActiveWorkoutViewTests : System.IDisposable
{
    private const double PRIMARY = 56;
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640)]
    [InlineData(UiTree.WIDE, 914)]
    [InlineData(914, UiTree.WIDE)]
    public Task TheActiveWorkoutMeetsTheTargetRules(double width, double height)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(width, height).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.NotEmpty(active.Activities[0].Sets);
            UiTree.Capture(window, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Active-{width:F0}x{height:F0}"));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task ARunningRestAndAPauseFitANarrowWindow(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Pause"))).ConfigureAwait(true);

            Assert.True(active.HasRest);
            Assert.True(UiTree.Find<Button>(window, UiTree.Text("SkipRest")).IsEffectivelyVisible);
            Assert.True(UiTree.Find<TextBlock>(window, UiTree.Text("PausedBanner")).IsEffectivelyVisible);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Active-rest-paused-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task TheRestBarHidesWhenTheRestIsOver()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);
            Assert.True(UiTree.Find<Button>(window, UiTree.Text("SkipRest")).IsEffectivelyVisible);

            _workspace.Clock.Advance(System.TimeSpan.FromSeconds(91));
            active.Tick();
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.False(UiTree.Has<Button>(window, UiTree.Text("SkipRest")));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RestOver"));
            Assert.True(UiTree.HasIcon(window, "IconCheck"));

            _workspace.Clock.Advance(System.TimeSpan.FromSeconds(10));
            active.Tick();
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("RestOver")));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<ProgressBar>(), static bar => bar.Classes.Contains("rest") && bar.IsEffectivelyVisible);
            Assert.True(CompleteSet(window).IsEffectivelyVisible);
        });
    }

    [Fact]
    public Task CompleteSetIsAtLeast56DpHighAndOutsideTheScrollArea()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            Button button = CompleteSet(window);

            Assert.True(button.Bounds.Height >= PRIMARY, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Complete set is {button.Bounds.Height} dp high."));
            Assert.Null(button.FindAncestorOfType<ScrollViewer>());
        });
    }

    [Fact]
    public Task CompleteSetStaysInTheWindowWhenTheNumericKeyboardTakesHalfTheScreen()
    {
        return Ui.RunAsync(async () =>
        {
            // With soft input AdjustResize, the keyboard makes the window shorter. 300 dp is a tall numeric keyboard.
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640 - 300).ConfigureAwait(true);
            Button button = CompleteSet(window);
            Point? origin = button.TranslatePoint(new Point(0, 0), window);

            _ = Assert.NotNull(origin);
            Assert.True(origin.Value.Y + button.Bounds.Height <= window.Bounds.Height, "Complete set is below the window.");
            Assert.True(button.Bounds.Height >= PRIMARY);
            UiTree.Capture(window, "Active-keyboard");
        });
    }

    [Fact]
    public Task CompleteSetFromTheScreenRecordsTheSet()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);

            TextBlock values = UiTree.All<TextBlock>(window).Single(block => string.Equals(block.Text, "100 kg × 5", System.StringComparison.Ordinal));
            Assert.True(values.IsEffectivelyVisible);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RestTitle") + " " + active.RestText);
            Assert.True(UiTree.HasIcon(window, "IconSkip"));
        });
    }

    [Fact]
    public Task DiscardAsksANamedQuestionThatMeetsTheTargetRules()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Discard"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("DiscardTitle"));
            _ = UiTree.Find<Button>(window, UiTree.Text("ConfirmDiscard"));
            Button cancel = UiTree.Find<Button>(window, UiTree.Text("Cancel"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("CompleteSet")));
            Assert.Same(cancel, window.FocusManager?.GetFocusedElement());
            UiTree.Capture(window, "Active-discard");
        });
    }

    [Fact]
    public Task ThePickerMeetsTheTargetRules()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("AddExercise"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("PickerTitle"));
            Assert.True(UiTree.Has<Button>(window, "Add Bench press"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("ClosePicker")), window.FocusManager?.GetFocusedElement());
            Assert.IsNotType<TextBox>(window.FocusManager?.GetFocusedElement());
            UiTree.Capture(window, "Active-picker");
        });
    }

    [Fact]
    public Task AnEmptyWorkoutFocusesAddExercise()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);

            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("AddExercise")), window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.Run(window));
        });
    }

    [Theory]
    [InlineData("not-started")]
    [InlineData("running")]
    [InlineData("paused")]
    [InlineData("stopped")]
    public Task TheCardioBlockMeetsTheTargetRulesInEachState(string state)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddCardioAsync(Core.Training.CardioType.IndoorCycling).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            if (!string.Equals(state, "not-started", System.StringComparison.Ordinal))
            {
                await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartCardio"))).ConfigureAwait(true);
                _workspace.Clock.Advance(System.TimeSpan.FromMinutes(12));
            }

            if (string.Equals(state, "paused", System.StringComparison.Ordinal))
            {
                await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Pause"))).ConfigureAwait(true);
                _workspace.Clock.Advance(System.TimeSpan.FromMinutes(2));
            }

            if (string.Equals(state, "stopped", System.StringComparison.Ordinal))
            {
                await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StopCardio"))).ConfigureAwait(true);
            }

            active.Tick();
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HeartRateUnavailable"));
            Assert.Equal(string.Equals(state, "not-started", System.StringComparison.Ordinal), UiTree.Has<Button>(window, UiTree.Text("StartCardio")));
            Assert.Equal(string.Equals(state, "running", System.StringComparison.Ordinal) || string.Equals(state, "paused", System.StringComparison.Ordinal), UiTree.Has<Button>(window, UiTree.Text("StopCardio")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("CompleteSet")));
            UiTree.Capture(window, "Cardio-" + state);
        });
    }

    [Fact]
    public Task TheSummaryFocusesDoneAndMeetsTheTargetRules()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Finish"))).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ConfirmFinish"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SummaryTitle"));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Done")), window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Summary-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Done"))).ConfigureAwait(true);
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout")), window.FocusManager?.GetFocusedElement());
        });
    }

    [Fact]
    public Task BackFromTheDetailFocusesTheHistoryRowThatOpenedIt()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            _ = await _workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Button[] rows = [.. UiTree.All<Button>(window).Where(static button => button.DataContext is HistoryItem)];
            Assert.Equal(3, rows.Length);
            object? opened = rows[1].DataContext;
            await UiTree.ClickAsync(rows[1]).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Detail-320");
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);

            Button focused = Assert.IsType<Button>(window.FocusManager?.GetFocusedElement());
            Assert.Equal(((HistoryItem)opened!).SessionId, Assert.IsType<HistoryItem>(focused.DataContext).SessionId);
        });
    }

    [Fact]
    public Task AWideShortWindowShowsTheSetsNextToTheInputs()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(914, UiTree.WIDE).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);

            TextBox weight = UiTree.All<TextBox>(window).First(static box => box.IsEffectivelyVisible);
            TextBlock sets = SetsHeading(window);
            ScrollViewer scroll = Assert.IsType<ScrollViewer>(sets.FindAncestorOfType<ScrollViewer>());
            Point? setsOrigin = sets.TranslatePoint(new Point(0, 0), scroll);
            Point? weightOrigin = weight.TranslatePoint(new Point(0, 0), scroll);

            _ = Assert.NotNull(setsOrigin);
            _ = Assert.NotNull(weightOrigin);
            Assert.True(setsOrigin.Value.X > weightOrigin.Value.X + weight.Bounds.Width, "The sets are not to the right of the inputs.");
            Assert.True(setsOrigin.Value.Y + sets.Bounds.Height <= scroll.Viewport.Height, "The sets are below the visible area.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    [Fact]
    public Task TheTwoPanesKeepTheTargetRulesAtTheSmallestWideWindowWithTheLargestText()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(640, 360, 2).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);

            AssertSetsBesideInputs(window, beside: true);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-640x360-200");
        });
    }

    [Fact]
    public Task TheLayoutChangesWhenTheWindowTurns()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            AssertSetsBesideInputs(window, beside: false);

            window.Width = 914;
            window.Height = UiTree.WIDE;
            UiTree.Settle();
            AssertSetsBesideInputs(window, beside: true);

            window.Width = UiTree.NARROW;
            window.Height = 640;
            UiTree.Settle();
            AssertSetsBesideInputs(window, beside: false);
        });
    }

    [Fact]
    public Task AnEmptyWorkoutInAWideWindowUsesTheFullWidth()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, 914, UiTree.WIDE).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            _ = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(Pane(window, "SidePane").Bounds.Width > window.Bounds.Width / 2, "The empty workout uses only one pane.");
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Active-empty-914x411");
        });
    }

    [Fact]
    public Task TheCardioBlockInAWideWindowShowsTheValuesNextToTheTime()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, 914, UiTree.WIDE).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddCardioAsync(Core.Training.CardioType.IndoorCycling).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            TextBlock elapsed = UiTree.All<TextBlock>(window).First(static block => block.IsEffectivelyVisible && string.Equals(block.Text, UiTree.Text("CardioElapsedLabel"), System.StringComparison.Ordinal));
            Button save = UiTree.Find<Button>(window, UiTree.Text("SaveCardio"));
            Point? elapsedOrigin = elapsed.TranslatePoint(new Point(0, 0), window);
            Point? saveOrigin = save.TranslatePoint(new Point(0, 0), window);
            _ = Assert.NotNull(elapsedOrigin);
            _ = Assert.NotNull(saveOrigin);
            Assert.True(saveOrigin.Value.X > elapsedOrigin.Value.X + elapsed.Bounds.Width, "The cardio values are not next to the time.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Cardio-914x411");
        });
    }

    [Fact]
    public Task ANarrowWindowShowsTheSetsBelowTheInputs()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);

            TextBox weight = UiTree.All<TextBox>(window).First(static box => box.IsEffectivelyVisible);
            TextBlock sets = SetsHeading(window);
            Point? setsOrigin = sets.TranslatePoint(new Point(0, 0), window);
            Point? weightOrigin = weight.TranslatePoint(new Point(0, 0), window);

            _ = Assert.NotNull(setsOrigin);
            _ = Assert.NotNull(weightOrigin);
            Assert.True(setsOrigin.Value.Y > weightOrigin.Value.Y + weight.Bounds.Height, "The sets are not below the inputs.");
        });
    }

    [Fact]
    public Task ANarrowWindowKeepsTheSpaceBetweenTheInputsAndTheSets()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);

            StackPanel main = Pane(window, "MainPane");
            StackPanel side = Pane(window, "SidePane");

            Assert.Equal(Resources.Size("Space8"), side.Bounds.Y - main.Bounds.Bottom, 3);
        });
    }

    [Fact]
    public Task AnEmptyNarrowWorkoutAddsNoSpaceAboveTheSidePane()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            _ = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal(0, Pane(window, "SidePane").Bounds.Y, 3);
        });
    }

    [Fact]
    public Task ALongStatusWrapsInsideTheWindow()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640).ConfigureAwait(true);
            active.Entry.WeightText = "abc";
            await UiTree.ClickAsync(CompleteSet(window)).ConfigureAwait(true);

            TextBlock status = UiTree.All<TextBlock>(window).Single(block => block.IsVisible && string.Equals(block.Text, UiTree.Text("StatusInvalidSet"), System.StringComparison.Ordinal));
            Point? origin = status.TranslatePoint(new Point(0, 0), window);
            _ = Assert.NotNull(origin);
            Assert.True(origin.Value.X + status.Bounds.Width <= window.Bounds.Width, "The status goes past the right edge.");
        });
    }

    private static StackPanel Pane(Window window, string name)
    {
        return UiTree.All<StackPanel>(window).Single(panel => string.Equals(panel.Name, name, System.StringComparison.Ordinal));
    }

    private static TextBlock SetsHeading(Window window)
    {
        return UiTree.All<TextBlock>(window).Single(static block => block.IsEffectivelyVisible && string.Equals(block.Text, UiTree.Text("SetsTitle"), System.StringComparison.Ordinal));
    }

    private static Button CompleteSet(Window window)
    {
        return UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
    }

    private static void AssertSetsBesideInputs(Window window, bool beside)
    {
        TextBox weight = UiTree.All<TextBox>(window).First(static box => box.IsEffectivelyVisible);
        TextBlock sets = SetsHeading(window);
        Point? setsOrigin = sets.TranslatePoint(new Point(0, 0), window);
        Point? weightOrigin = weight.TranslatePoint(new Point(0, 0), window);
        _ = Assert.NotNull(setsOrigin);
        _ = Assert.NotNull(weightOrigin);
        Assert.Equal(beside, setsOrigin.Value.X > weightOrigin.Value.X + weight.Bounds.Width);
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> ShowWorkoutAsync(double width, double height, double textScale = 1)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active);
    }
}
