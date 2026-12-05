using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>AC-027 and AC-056: touch targets of at least 48 x 48 dp, and 56 dp for the primary workout action.</summary>
public sealed class SharedControlTests
{
    [Fact]
    public Task APrimaryWorkoutButtonIsAtLeast56DpHigh()
    {
        return Ui.RunAsync(() =>
        {
            Button button = new() { Content = "A", Classes = { "primary" } };

            Show(button);

            Assert.True(button.Bounds.Height >= 56, string.Create(CultureInfo.InvariantCulture, $"Height is {button.Bounds.Height}."));
        });
    }

    [Fact]
    public Task AButtonIsAtLeast48By48Dp()
    {
        return Ui.RunAsync(() =>
        {
            Button button = new() { Content = "A" };

            Show(button);

            Assert.True(button.Bounds.Height >= 48 && button.Bounds.Width >= 48, $"Size is {button.Bounds.Size}.");
        });
    }

    [Fact]
    public Task AnIconButtonIsAtLeast48By48Dp()
    {
        return Ui.RunAsync(() =>
        {
            Button button = new() { Classes = { "icon" }, Content = new PathIcon() };

            Show(button);

            Assert.True(button.Bounds.Height >= 48 && button.Bounds.Width >= 48, $"Size is {button.Bounds.Size}.");
        });
    }

    [Fact]
    public Task ATextBoxIsAtLeast48DpHigh()
    {
        return Ui.RunAsync(() =>
        {
            TextBox box = new();

            Show(box);

            Assert.True(box.Bounds.Height >= 48, string.Create(CultureInfo.InvariantCulture, $"Height is {box.Bounds.Height}."));
        });
    }

    [Fact]
    public Task AToggleButtonIsAtLeast48By48Dp()
    {
        return Ui.RunAsync(() =>
        {
            ToggleButton toggle = new() { Content = "A" };

            Show(toggle);

            Assert.True(toggle.Bounds.Height >= 48 && toggle.Bounds.Width >= 48, $"Size is {toggle.Bounds.Size}.");
        });
    }

    private static void Show(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        Window window = new() { Width = 320, Height = 640, Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();
    }
}
