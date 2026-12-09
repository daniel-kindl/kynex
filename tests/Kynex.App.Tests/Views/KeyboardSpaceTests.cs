using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-056: the screen gets shorter by the part that the keyboard covers, so the bottom action stays above the keyboard.
/// When the keyboard closes, the screen gets its full height again, also when Android closes the keyboard with the
/// predictive back animation, which has no fixed duration (issue #110).
/// </summary>
public sealed class KeyboardSpaceTests
{
    private static readonly Rect s_keyboard = new(0, 500, 400, 300);

    [Fact]
    public Task AnOpenKeyboardMakesTheScreenShorterByThePartThatItCovers()
    {
        return Ui.RunAsync(() =>
        {
            (Window window, KeyboardSpace space) = Show();

            space.Refresh(InputPaneState.Open, s_keyboard, TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            Assert.Equal(300, space.Padding.Bottom);
            Assert.Equal(500, space.Child!.Bounds.Height);
        });
    }

    [Fact]
    public Task AClosedKeyboardGivesBackTheFullHeight()
    {
        return Ui.RunAsync(() =>
        {
            (Window window, KeyboardSpace space) = Show();
            space.Refresh(InputPaneState.Open, s_keyboard, TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            space.Refresh(InputPaneState.Closed, new Rect(0, 800, 400, 0), TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            Assert.Equal(0, space.Padding.Bottom);
            Assert.Equal(800, space.Child!.Bounds.Height);
        });
    }

    [Fact]
    public Task AClosedKeyboardGivesBackTheFullHeightAlsoWhenTheCoveredPartIsOld()
    {
        return Ui.RunAsync(() =>
        {
            (Window window, KeyboardSpace space) = Show();
            space.Refresh(InputPaneState.Open, s_keyboard, TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            space.Refresh(InputPaneState.Closed, s_keyboard, TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            Assert.Equal(0, space.Padding.Bottom);
            Assert.Equal(800, space.Child!.Bounds.Height);
        });
    }

    [Fact]
    public Task AKeyboardThatClosesWithNoFixedDurationGivesBackTheFullHeight()
    {
        return Ui.RunAsync(() =>
        {
            (Window window, KeyboardSpace space) = Show();
            space.Refresh(InputPaneState.Open, s_keyboard, TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            // Avalonia gives the duration of the predictive back animation as -1 ms.
            space.Refresh(InputPaneState.Closed, new Rect(0, 800, 400, 0), TimeSpan.FromMilliseconds(-1), easing: null);
            window.UpdateLayout();

            Assert.Equal(0, space.Padding.Bottom);
            Assert.Equal(800, space.Child!.Bounds.Height);
        });
    }

    [Fact]
    public Task AKeyboardBelowTheScreenTakesNoSpace()
    {
        return Ui.RunAsync(() =>
        {
            (Window window, KeyboardSpace space) = Show();

            space.Refresh(InputPaneState.Open, new Rect(0, 900, 400, 300), TimeSpan.Zero, easing: null);
            window.UpdateLayout();

            Assert.Equal(0, space.Padding.Bottom);
        });
    }

    private static (Window Window, KeyboardSpace Space) Show()
    {
        KeyboardSpace space = new() { Child = new Border() };
        Window window = new() { Width = 400, Height = 800, Content = space };
        window.Show();
        window.UpdateLayout();
        return (window, space);
    }
}
