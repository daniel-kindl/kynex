using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>The workout sheet: what the accessibility tree and the focus do while it is open, and the menu of each exercise.</summary>
public sealed class ActiveWorkoutSheetBehaviorViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task WhileTheSheetIsOpenThePageIsNotInTheAccessibilityTreeAndComesBackWhenItCloses()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active, _) = await ShowWorkoutAsync().ConfigureAwait(true);
            string complete = UiTree.Text("CompleteSet");
            Assert.Contains(complete, AccessibleNames(window), StringComparer.Ordinal);

            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);

            string[] names = AccessibleNames(window);
            Assert.DoesNotContain(complete, names, StringComparer.Ordinal);
            Assert.DoesNotContain(UiTree.Text("Pause"), names, StringComparer.Ordinal);
            Assert.Contains(UiTree.Text("Finish"), names, StringComparer.Ordinal);
            Assert.Contains(UiTree.Text("CloseSheet"), names, StringComparer.Ordinal);

            await active.CloseSheetCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.Contains(complete, AccessibleNames(window), StringComparer.Ordinal);
        });
    }

    [Fact]
    public Task TheFocusMovesIntoTheSheetStaysThereAndReturnsToTheTitleWhenItCloses()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active, _) = await ShowWorkoutAsync().ConfigureAwait(true);
            Button title = TitleButton(window);

            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);

            Button close = UiTree.Find<Button>(window, UiTree.Text("CloseSheet"));
            Assert.Same(close, window.FocusManager?.GetFocusedElement());
            Border sheet = UiTree.All<Border>(window).Single(static border => border.Classes.Contains("sheet"));
            Assert.False(UiTree.Find<Button>(window, UiTree.Text("CompleteSet")).IsEffectivelyEnabled);
            for (int step = 0; step < 12; step++)
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, keySymbol: null);
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, keySymbol: null);
                UiTree.Settle();
                Control focused = Assert.IsType<Control>(window.FocusManager?.GetFocusedElement(), exactMatch: false);
                Assert.Contains(sheet, focused.GetVisualAncestors());
            }

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CloseSheet"))).ConfigureAwait(true);

            Assert.False(active.IsSheetOpen);
            Assert.Same(title, window.FocusManager?.GetFocusedElement());
        });
    }

    [Fact]
    public Task TheMenuOfAnExerciseHasMoveUpMoveDownAndRemoveAndClosesAgain()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active, _) = await ShowWorkoutAsync(withBench: true).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, "Remove Back squat"));
            Button opener = UiTree.Find<Button>(window, "Actions for Back squat");
            Assert.True(opener.Bounds.Width >= 48 && opener.Bounds.Height >= 48);

            await UiTree.ClickAsync(opener).ConfigureAwait(true);

            Assert.False(UiTree.Find<Button>(window, "Move up Back squat").IsEffectivelyEnabled);
            Assert.True(UiTree.Find<Button>(window, "Move down Back squat").IsEffectivelyEnabled);
            Assert.True(HasClass(UiTree.Find<Button>(window, "Remove Back squat"), "destructive"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-sheet-menu");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for Bench press")).ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, "Remove Back squat"));
            Assert.True(UiTree.Find<Button>(window, "Move up Bench press").IsEffectivelyEnabled);
            Assert.False(UiTree.Find<Button>(window, "Move down Bench press").IsEffectivelyEnabled);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for Bench press")).ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, "Remove Bench press"));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for Back squat")).ConfigureAwait(true);
            await active.CloseSheetCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, "Remove Back squat"));
        });
    }

    [Fact]
    public Task MoveDownMovesTheExerciseAndClosesItsMenu()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active, _) = await ShowWorkoutAsync(withBench: true).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for Back squat")).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Move down Back squat")).ConfigureAwait(true);

            Assert.Equal("Bench press|Back squat", string.Join('|', active.Activities.Select(static item => item.Name)));
            Assert.True(active.IsSheetOpen);
            Assert.False(UiTree.Has<Button>(window, "Move down Back squat"));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for Back squat")).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Move up Back squat")).ConfigureAwait(true);
            Assert.Equal("Back squat|Bench press", string.Join('|', active.Activities.Select(static item => item.Name)));
        });
    }

    [Fact]
    public Task RemoveAsksFirstAndKeepsTheExerciseUntilConfirmed()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active, _) = await ShowWorkoutAsync(withBench: true).ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for Bench press")).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Remove Bench press")).ConfigureAwait(true);

            Assert.True(active.HasConfirmation);
            Assert.False(active.IsSheetOpen);
            Assert.Equal(2, active.Activities.Count);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ConfirmRemoveActivity"))).ConfigureAwait(true);
            Assert.Equal("Back squat", Assert.Single(active.Activities).Name);
        });
    }

    [Fact]
    public Task AndroidBackClosesTheSheetAndKeepsTheWorkoutOnScreen()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active, Navigator navigator) = await ShowWorkoutAsync().ConfigureAwait(true);
            await UiTree.OpenWorkoutSheetAsync(window).ConfigureAwait(true);

            bool handled = await navigator.GoBackAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(handled);
            Assert.False(active.IsSheetOpen);
            Assert.Same(active, navigator.Current);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Finish")));
        });
    }

    private static bool HasClass(Control control, string name)
    {
        return control.Classes.Contains(name);
    }

    private static Button TitleButton(Window window)
    {
        return UiTree.All<Button>(window).Single(static button => button.Classes.Contains("title"));
    }

    private static string[] AccessibleNames(Window window)
    {
        List<string> names = [];
        void Walk(AutomationPeer peer)
        {
            if ((peer.IsControlElement() || peer.IsContentElement()) && peer.GetName() is { Length: > 0 } name)
            {
                names.Add(name);
            }

            foreach (AutomationPeer child in peer.GetChildren())
            {
                Walk(child);
            }
        }

        Walk(ControlAutomationPeer.CreatePeerForElement(window));
        return [.. names];
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active, Navigator Navigator)> ShowWorkoutAsync(bool withBench = false)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        if (withBench)
        {
            await active.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
        }

        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active, navigator);
    }
}
