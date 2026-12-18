using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>Touch targets of at least 48 x 48 dp, and 56 dp for the primary workout action.</summary>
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

    [Theory]
    [InlineData("quiet destructive")]
    [InlineData("destructive")]
    public Task ADestructiveTextActionIsRed(string classes)
    {
        return Ui.RunAsync(() =>
        {
            Button button = new() { Content = "Delete" };
            button.Classes.AddRange(classes.Split(' '));

            Show(button);

            Assert.Equal(Resources.Color("DangerTextColor"), Assert.IsType<ISolidColorBrush>(Label(button).Foreground, exactMatch: false).Color);
        });
    }

    [Fact]
    public Task ADestructiveIconActionIsRed()
    {
        return Ui.RunAsync(() =>
        {
            Avalonia.Controls.Shapes.Path icon = new() { Classes = { "icon" } };
            Button button = new() { Content = icon, Classes = { "icon", "destructive" } };

            Show(button);

            Assert.Equal(Resources.Color("DangerTextColor"), Assert.IsType<ISolidColorBrush>(icon.Stroke, exactMatch: false).Color);
        });
    }

    [Theory]
    [InlineData(":pressed")]
    [InlineData(":pointerover")]
    public Task APressedDestructiveActionStaysRed(string state)
    {
        return Ui.RunAsync(() =>
        {
            Button button = new() { Content = "Delete", Classes = { "quiet", "destructive" } };
            ((IPseudoClasses)button.Classes).Set(state, value: true);

            Show(button);

            Assert.Equal(Resources.Color("DangerTextColor"), Assert.IsType<ISolidColorBrush>(Label(button).Foreground, exactMatch: false).Color);
        });
    }

    [Fact]
    public Task ADisabledDestructiveIconIsNotRed()
    {
        return Ui.RunAsync(() =>
        {
            Avalonia.Controls.Shapes.Path icon = new() { Classes = { "icon" } };
            Button button = new() { Content = icon, Classes = { "icon", "destructive" }, IsEnabled = false };

            Show(button);

            Assert.Equal(Resources.Color("TextDisabledColor"), Assert.IsType<ISolidColorBrush>(icon.Stroke, exactMatch: false).Color);
        });
    }

    [Fact]
    public Task APrimaryActionIsNotRed()
    {
        return Ui.RunAsync(() =>
        {
            Button button = new() { Content = "Finish", Classes = { "primary" } };

            Show(button);

            Assert.NotEqual(Resources.Color("DangerTextColor"), Assert.IsType<ISolidColorBrush>(Label(button).Foreground, exactMatch: false).Color);
        });
    }

    private static TextBlock Label(Button button)
    {
        return button.GetVisualDescendants().OfType<TextBlock>().First();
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
