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

    private static bool IsInView(Control control, ScrollViewer page)
    {
        Rect? bounds = control.TransformToVisual(page) is { } transform ? new Rect(control.Bounds.Size).TransformToAABB(transform) : null;
        return bounds is { } rect && rect.Top >= -0.5 && rect.Bottom <= page.Viewport.Height + 0.5;
    }
}
