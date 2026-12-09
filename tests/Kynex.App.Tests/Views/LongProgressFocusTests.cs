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
using Kynex.Infrastructure.Benchmarks;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-039 and AC-060: a long Progress builds only the sections on the screen, and Tab and Shift+Tab still reach each
/// section in the visual order.
/// </summary>
public sealed class LongProgressFocusTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TabReachesEachControlInTheSameOrderAsAPageThatIsBuiltWhole()
    {
        return Ui.RunAsync(async () =>
        {
            await PerfWorkload.SeedAsync(_workspace.Store, 60, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);

            // A window taller than the page builds each section. A phone window builds only the sections on the screen.
            List<Stop> whole = await WalkAsync(height: 4000).ConfigureAwait(true);
            List<Stop> onScreen = await WalkAsync(height: 640).ConfigureAwait(true);

            Assert.True(whole.Select(static stop => stop.Name).SequenceEqual(onScreen.Select(static stop => stop.Name), StringComparer.Ordinal), "WHOLE " + string.Join(" / ", whole.Select(static stop => stop.Name + (stop.InContent ? string.Empty : "(out)"))) + " ONSCREEN " + string.Join(" / ", onScreen.Select(static stop => stop.Name + (stop.InContent ? string.Empty : "(out)"))));
            Assert.Contains(onScreen, static stop => IsEditZones(stop.Control));
            Assert.True(onScreen.Count >= 15, $"Tab reached only {onScreen.Count} controls.");
            List<Stop> page = [.. onScreen.TakeWhile(static stop => stop.InContent)];
            for (int index = 1; index < page.Count; index++)
            {
                Assert.True(page[index].Top >= page[index - 1].Top - 1, $"\"{page[index].Name}\" gets focus after \"{page[index - 1].Name}\", but it is above it.");
            }
        });
    }

    [Fact]
    public Task ShiftTabReachesEachControlInTheSameOrderAsAPageThatIsBuiltWhole()
    {
        return Ui.RunAsync(async () =>
        {
            await PerfWorkload.SeedAsync(_workspace.Store, 60, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);

            List<Stop> whole = await WalkAsync(height: 4000, back: true).ConfigureAwait(true);
            List<Stop> onScreen = await WalkAsync(height: 640, back: true).ConfigureAwait(true);

            Assert.True(whole.Select(static stop => stop.Name).SequenceEqual(onScreen.Select(static stop => stop.Name), StringComparer.Ordinal), "WHOLE " + string.Join(" / ", whole.Select(static stop => stop.Name + (stop.InContent ? string.Empty : "(out)"))) + " ONSCREEN " + string.Join(" / ", onScreen.Select(static stop => stop.Name + (stop.InContent ? string.Empty : "(out)"))));
            Assert.Contains(onScreen, static stop => IsEditZones(stop.Control));
            Assert.True(onScreen.Count >= 15, $"Shift+Tab reached only {onScreen.Count} controls.");
        });
    }

    [Fact]
    public Task ShiftTabFromTheBottomBarEndsAtEditZones()
    {
        return Ui.RunAsync(async () =>
        {
            await PerfWorkload.SeedAsync(_workspace.Store, 60, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);
            (Window window, ScrollViewer content) = await ShowAllPeriodAsync(height: 640).ConfigureAwait(true);
            Assert.DoesNotContain(UiTree.All<Button>(window), IsEditZones);
            List<Stop> order = TabOrder(window, content);
            int editZones = order.FindIndex(static stop => IsEditZones(stop.Control));
            Assert.True(editZones > 0, "Tab did not reach Edit zones.");
            Stop afterList = order[editZones + 1];
            Assert.False(afterList.InContent);

            // Back to the top, so that Edit zones is not built, then Shift+Tab from the first control after the list.
            Assert.True(afterList.Control.Focus(NavigationMethod.Tab));
            content.ScrollToHome();
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.DoesNotContain(UiTree.All<Button>(window), IsEditZones);
            Press(window, RawInputModifiers.Shift);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(window.FocusManager?.GetFocusedElement() is Button focused && IsEditZones(focused), "Shift+Tab did not end at Edit zones.");
        });
    }

    [Fact]
    public Task TheStatusAndTheTitleStayBuiltWhileTheEndOfThePageShows()
    {
        return Ui.RunAsync(async () =>
        {
            await PerfWorkload.SeedAsync(_workspace.Store, 60, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);
            (Window window, ScrollViewer content) = await ShowAllPeriodAsync(height: 640).ConfigureAwait(true);

            content.ScrollToEnd();
            await UiTree.WaitAsync().ConfigureAwait(true);

            List<TextBlock> texts = [.. content.GetVisualDescendants().OfType<TextBlock>()];
            Assert.Contains(texts, static block => AutomationProperties.GetLiveSetting(block) == AutomationLiveSetting.Assertive);
            Assert.Contains(texts, static block => string.Equals(block.Text, UiTree.Text("ProgressTitle"), StringComparison.Ordinal) && AutomationProperties.GetHeadingLevel(block) == 1);
            window.Close();
        });
    }

    /// <summary>Shows Progress with the All period and walks the whole cycle of Tab from the first period choice.</summary>
    /// <param name="height">The height of the window.</param>
    /// <param name="back">True for Shift+Tab.</param>
    /// <returns>The controls in the order of Tab.</returns>
    private async Task<List<Stop>> WalkAsync(double height, bool back = false)
    {
        (Window window, ScrollViewer content) = await ShowAllPeriodAsync(height).ConfigureAwait(true);
        RadioButton first = UiTree.All<RadioButton>(window).First(static button => button.DataContext is ProgressChoice choice && string.Equals(choice.Group, "Periods", StringComparison.Ordinal));
        Assert.True(first.Focus(NavigationMethod.Tab));
        List<Stop> order = [new Stop(first, InContent: true, first.TranslatePoint(default, content)!.Value.Y + content.Offset.Y, UiTree.NameOf(first)), .. TabOrder(window, content, UiTree.NameOf(first), back)];
        window.Close();
        return order;
    }

    private async Task<(Window Window, ScrollViewer Content)> ShowAllPeriodAsync(double height)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, height: height).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
        await Assert.IsType<ProgressViewModel>(navigator.Current).Periods[2].SelectCommand.ExecuteAsync().ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        ScrollViewer content = UiTree.All<TextBlock>(window)
            .Single(static block => string.Equals(block.Text, UiTree.Text("ProgressTitle"), StringComparison.Ordinal) && AutomationProperties.GetHeadingLevel(block) == 1)
            .FindAncestorOfType<ScrollViewer>()!;
        return (window, content);
    }

    private static bool IsEditZones(Control control)
    {
        return control is Button { Content: string text } && string.Equals(text, UiTree.Text("EditZones"), StringComparison.Ordinal);
    }

    /// <summary>Gives each control that Tab reaches, with its place at the time it has the focus.</summary>
    /// <param name="window">The window.</param>
    /// <param name="content">The scroll viewer of the screen.</param>
    /// <param name="stopAt">The name of the control where the cycle ends, or null for the first control of the walk.</param>
    /// <param name="back">True for Shift+Tab.</param>
    /// <returns>The controls in the order of Tab.</returns>
    private static List<Stop> TabOrder(Window window, ScrollViewer content, string? stopAt = null, bool back = false)
    {
        List<Stop> order = [];
        for (int step = 0; step < 120; step++)
        {
            Press(window, back ? RawInputModifiers.Shift : RawInputModifiers.None);
            UiTree.Settle();
            if (window.FocusManager?.GetFocusedElement() is not Control control
                || (order.Count > 0 && ReferenceEquals(order[0].Control, control))
                || (stopAt is not null && string.Equals(UiTree.NameOf(control), stopAt, StringComparison.Ordinal)))
            {
                break;
            }

            bool inContent = control.GetVisualAncestors().Contains(content);
            double top = inContent ? control.TranslatePoint(default, content)!.Value.Y + content.Offset.Y : 0;
            order.Add(new Stop(control, inContent, top, UiTree.NameOf(control)));
        }

        return order;
    }

    private static void Press(Window window, RawInputModifiers modifiers)
    {
        window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, keySymbol: null);
        window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, keySymbol: null);
    }

    private sealed record Stop(Control Control, bool InContent, double Top, string? Name);
}
