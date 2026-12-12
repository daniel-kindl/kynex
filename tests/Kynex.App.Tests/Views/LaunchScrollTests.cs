using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-062: Home opens at the top after launch, also when the first layout has a viewport that is shorter than the final
/// one, as it can on Android while the window and the insets settle (issue #121).
/// </summary>
public sealed class LaunchScrollTests : System.IDisposable
{
    /// <summary>A window so short that the page viewport is shorter than the first button, before the window settles.</summary>
    private const double SHORT = 100;

    /// <summary>A phone height at which the page still scrolls.</summary>
    private const double PHONE = 640;

    /// <summary>A height at which Start a routine is below the fold of Home.</summary>
    private const double FOLD = 200;

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task HomeOpensAtTheTopWhenTheViewportGrowsAfterTheFirstLayout()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.WIDE, SHORT).ConfigureAwait(true);
            _ = Assert.IsType<HomeViewModel>(navigator.Current);
            Button start = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
            Assert.True(start.IsFocused, "The first screen focus did not go to the first button, so the test proves nothing.");

            window.Height = PHONE;
            await UiTree.WaitAsync().ConfigureAwait(true);

            ScrollViewer page = start.FindAncestorOfType<ScrollViewer>()!;
            Assert.Equal(0, page.Offset.Y);
            TextBlock title = UiTree.Find<TextBlock>(window, UiTree.Text("HomeTitle"));
            Assert.True(IsInView(title, page), "The title is not in view.");
            Assert.True(IsInView(start, page), "The first button is not in view.");
            Assert.Same(start, window.FocusManager?.GetFocusedElement());
        });
    }

    [Fact]
    public Task AFocusMoveAfterLaunchStillBringsTheControlIntoView()
    {
        return Ui.RunAsync(async () =>
        {
            // Home fits on a phone, so a short window puts Start a routine below the fold.
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, UiTree.WIDE, FOLD).ConfigureAwait(true);
            Button start = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
            ScrollViewer page = start.FindAncestorOfType<ScrollViewer>()!;
            Assert.Equal(0, page.Offset.Y);
            Assert.False(page.IsSet(ScrollViewer.BringIntoViewOnFocusChangeProperty), "The launch focus left a value on the page.");
            Button last = UiTree.Find<Button>(window, UiTree.Text("StartRoutine"));
            Assert.False(IsInView(last, page), "Start a routine is already in view, so the test proves nothing.");

            _ = last.Focus(NavigationMethod.Tab);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(page.Offset.Y > 0, "A Tab focus below the fold did not scroll the page.");
            Assert.True(IsInView(last, page), "The focused button is not in view.");
        });
    }

    private static bool IsInView(Control control, ScrollViewer page)
    {
        Rect? bounds = control.TransformToVisual(page) is { } transform ? new Rect(control.Bounds.Size).TransformToAABB(transform) : null;
        return bounds is { } rect && rect.Top >= 0 && rect.Bottom <= page.Viewport.Height;
    }
}
