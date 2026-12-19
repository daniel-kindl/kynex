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

/// <summary>
/// After Complete set, the next set card is in view above the bottom bar, so the steppers never hide below the fold
/// when the done sets grow.
/// </summary>
public sealed class SetLogScrollTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.WIDE, 640)]
    [InlineData(UiTree.NARROW, 560)]
    public Task TheCurrentSetCardScrollsIntoViewAfterEachCompletedSet(double width, double height)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            StackPanel card = UiTree.All<StackPanel>(window).Single(static panel => string.Equals(panel.Name, "CurrentSet", StringComparison.Ordinal));
            ScrollViewer page = card.FindAncestorOfType<ScrollViewer>()!;

            bool belowFoldWithoutScroll = false;
            for (int set = 1; set <= 6; set++)
            {
                active.Entry.WeightText = "100";
                active.Entry.RepsText = "5";
                double before = page.Offset.Y;
                await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
                await UiTree.WaitAsync().ConfigureAwait(true);

                belowFoldWithoutScroll |= page.Offset.Y > before;
                Assert.True(IsInView(card, page), "After set " + set.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", the current set card is not fully in view.");
            }

            Assert.True(belowFoldWithoutScroll, "The card never reached the fold, so the test proves nothing.");
        });
    }

    [Fact]
    public Task TheFirstSetAfterReturningFromTheSensorScreenAlsoScrolls()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 560).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            for (int set = 1; set <= 3; set++)
            {
                await CompleteAsync(window, active).ConfigureAwait(true);
            }

            await navigator.ShowSensorsAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));
            await UiTree.WaitAsync().ConfigureAwait(true);
            StackPanel card = CurrentSet(window);
            ScrollViewer page = card.FindAncestorOfType<ScrollViewer>()!;
            page.Offset = default;
            UiTree.Settle();

            await CompleteAsync(window, active).ConfigureAwait(true);

            Assert.True(IsInView(card, page), "After the return from the sensor screen, the first set did not scroll into view.");
        });
    }

    [Fact]
    public Task SavingAnEditedSetKeepsThatSetInView()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 560).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            for (int set = 1; set <= 4; set++)
            {
                await CompleteAsync(window, active).ConfigureAwait(true);
            }

            Button row = UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5");
            ScrollViewer page = row.FindAncestorOfType<ScrollViewer>()!;
            row.BringIntoView();
            UiTree.Settle();
            await UiTree.ClickAsync(row).ConfigureAwait(true);
            active.Editor.RepsText = "6";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Save set 1")).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(IsInView(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 6"), page), "Saving an edit scrolled the edited set out of view.");
        });
    }

    [Fact]
    public Task SwitchingToAnExerciseWithMoreSetsDoesNotScroll()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 560).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            for (int set = 1; set <= 6; set++)
            {
                await CompleteAsync(window, active).ConfigureAwait(true);
            }

            await active.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await CompleteAsync(window, active).ConfigureAwait(true);
            StackPanel card = CurrentSet(window);
            ScrollViewer page = card.FindAncestorOfType<ScrollViewer>()!;
            page.Offset = default;
            UiTree.Settle();

            await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal(6, active.Selected?.Sets.Count);
            Assert.True(page.Offset.Y == 0, "Switching the exercise scrolled the page.");
            Assert.False(IsInView(card, page), "The card is in view without a scroll, so the test proves nothing.");
        });
    }

    private static StackPanel CurrentSet(Window window)
    {
        return UiTree.All<StackPanel>(window).Single(static panel => string.Equals(panel.Name, "CurrentSet", StringComparison.Ordinal));
    }

    private static async Task CompleteAsync(Window window, ActiveWorkoutViewModel active)
    {
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
    }

    private static bool IsInView(Control control, ScrollViewer page)
    {
        Rect? bounds = control.TransformToVisual(page) is { } transform ? new Rect(control.Bounds.Size).TransformToAABB(transform) : null;
        return bounds is { } rect && rect.Top >= -0.5 && rect.Bottom <= page.Viewport.Height + 0.5;
    }
}
