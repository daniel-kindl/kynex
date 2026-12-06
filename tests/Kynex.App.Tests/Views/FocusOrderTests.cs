using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>AC-060: Tab moves the keyboard focus in the visual order, from the header to Complete set.</summary>
public sealed class FocusOrderTests : IDisposable
{
    private const double SAME_ROW = 16;
    private const int HEADER = 0;
    private const int CONTENT = 1;
    private const int BOTTOM_BAR = 2;
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TabMovesFocusInTheVisualOrderAndEndsAtCompleteSet()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            await Assert.IsType<ActiveWorkoutViewModel>(navigator.Current).AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Button completeSet = UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
            ScrollViewer content = completeSet.FindAncestorOfType<Grid>()!.GetVisualDescendants().OfType<ScrollViewer>().First();

            List<Control> order = TabOrder(window);

            Assert.Same(completeSet, order[^1]);
            Assert.True(order.Count >= 10, $"Tab reached only {order.Count} controls.");
            for (int index = 1; index < order.Count; index++)
            {
                AssertAfter(order[index - 1], order[index], content);
            }
        });
    }

    [Fact]
    public Task TabMovesFocusInTheVisualOrderOfTheZoneSettingsAndEndsAtSave()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowZonesAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Button save = UiTree.Find<Button>(window, UiTree.Text("SaveZones"));
            ScrollViewer content = save.FindAncestorOfType<Grid>()!.GetVisualDescendants().OfType<ScrollViewer>().First();
            Button back = Assert.IsType<Button>(window.FocusManager?.GetFocusedElement());

            // Back has the focus when the screen opens, so the cycle of Tab ends at Back. Back is first in the visual order.
            List<Control> order = TabOrder(window);
            Assert.Same(back, order[^1]);
            order.RemoveAt(order.Count - 1);
            order.Insert(0, back);

            Assert.Same(save, order[^1]);
            Assert.True(order.Count >= 10, $"Tab reached only {order.Count} controls.");
            for (int index = 1; index < order.Count; index++)
            {
                AssertAfter(order[index - 1], order[index], content);
            }
        });
    }

    [Fact]
    public Task TabMovesFocusInTheVisualOrderOfProgress()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            ScrollViewer content = UiTree.All<TextBlock>(window)
                .Single(static block => string.Equals(block.Text, UiTree.Text("ProgressTitle"), StringComparison.Ordinal) && AutomationProperties.GetHeadingLevel(block) == 1)
                .FindAncestorOfType<ScrollViewer>()!;

            object? first = window.FocusManager?.GetFocusedElement();

            // The first choice has the focus when the screen opens, so the cycle of Tab ends at it.
            List<Control> order = [.. TabOrder(window).Where(control => control.GetVisualAncestors().Contains(content))];
            Assert.Same(first, order[^1]);
            order.Insert(0, order[^1]);
            order.RemoveAt(order.Count - 1);

            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("EditZones")), order[^1]);
            Assert.True(order.Count >= 6, $"Tab reached only {order.Count} controls.");
            for (int index = 1; index < order.Count; index++)
            {
                AssertAfter(order[index - 1], order[index], content);
            }
        });
    }

    private static List<Control> TabOrder(Window window)
    {
        List<Control> order = [];
        for (int step = 0; step < 60; step++)
        {
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, keySymbol: null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, keySymbol: null);
            UiTree.Settle();
            if (window.FocusManager?.GetFocusedElement() is not Control control || order.Contains(control))
            {
                break;
            }

            order.Add(control);
        }

        return order;
    }

    private static void AssertAfter(Control before, Control after, ScrollViewer content)
    {
        int first = Region(before, content);
        int second = Region(after, content);
        Assert.True(first <= second, $"\"{UiTree.NameOf(after)}\" gets focus after \"{UiTree.NameOf(before)}\", but it is above it.");
        if (first != second)
        {
            return;
        }

        Point a = Position(before, content);
        Point b = Position(after, content);
        bool sameRow = Math.Abs(b.Y - a.Y) <= SAME_ROW;
        Assert.True(sameRow ? b.X > a.X : b.Y > a.Y, $"\"{UiTree.NameOf(after)}\" is not right of or below \"{UiTree.NameOf(before)}\".");
    }

    private static int Region(Control control, ScrollViewer content)
    {
        return control.GetVisualAncestors().Contains(content) ? CONTENT : OutsideRegion(control, content);
    }

    private static int OutsideRegion(Control control, ScrollViewer content)
    {
        return control.TranslatePoint(default, content)!.Value.Y < 0 ? HEADER : BOTTOM_BAR;
    }

    private static Point Position(Control control, ScrollViewer content)
    {
        Point inViewport = control.TranslatePoint(default, content)!.Value;
        return new Point(inViewport.X + content.Offset.X, inViewport.Y + content.Offset.Y);
    }
}
