using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>A label and its value share one line when they fit, and stack when they do not (AC-060).</summary>
public sealed class LabelValuePanelTests
{
    [Fact]
    public Task TheValueEndsOnTheRightEdgeWhenBothFit()
    {
        return Ui.RunAsync(static () =>
        {
            (LabelValuePanel line, TextBlock label, TextBlock value) = Line();

            line.Measure(new Size(400, double.PositiveInfinity));
            line.Arrange(new Rect(0, 0, 400, line.DesiredSize.Height));

            Assert.Equal(0, label.Bounds.Y);
            Assert.Equal(0, value.Bounds.Y);
            Assert.Equal(400, value.Bounds.Right, 3);
            Assert.True(label.Bounds.Right <= value.Bounds.Left - 12);
        });
    }

    [Fact]
    public Task TheValueGoesUnderTheLabelWhenTheyDoNotFit()
    {
        return Ui.RunAsync(static () =>
        {
            (LabelValuePanel line, TextBlock label, TextBlock value) = Line();

            line.Measure(new Size(120, double.PositiveInfinity));
            line.Arrange(new Rect(0, 0, 120, line.DesiredSize.Height));

            Assert.Equal(0, value.Bounds.X);
            Assert.Equal(label.Bounds.Bottom, value.Bounds.Y, 3);
            Assert.Equal(label.DesiredSize.Height + value.DesiredSize.Height, line.DesiredSize.Height, 3);
        });
    }

    private static (LabelValuePanel Line, TextBlock Label, TextBlock Value) Line()
    {
        TextBlock label = new() { Text = "Quadriceps", TextWrapping = TextWrapping.Wrap };
        TextBlock value = new() { Text = "1,250 kg (50%)", TextWrapping = TextWrapping.Wrap };
        LabelValuePanel line = new() { Spacing = 12, Children = { label, value } };
        return (line, label, value);
    }
}
