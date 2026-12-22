using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>A row of choices has equal widths, then the widths of its labels, and stacks only when the labels do not fit.</summary>
public sealed class EqualRowPanelTests
{
    [Theory]
    [InlineData(208, "0,0,100,40", "108,0,100,40")]
    [InlineData(207, "0,0,99,40", "108,0,99,40")]
    [InlineData(158, "0,0,55,40", "63,0,95,40")]
    [InlineData(138, "0,0,45,40", "53,0,85,40")]
    [InlineData(127, "0,0,127,40", "0,48,127,40")]
    public Task TheChoicesShareTheRowBeforeTheyStack(double width, string first, string second)
    {
        return Ui.RunAsync(() =>
        {
            // The labels need 40 and 80, with 8 between them.
            EqualRowPanel panel = new() { Spacing = 8 };
            panel.Children.AddRange([new Border { MinWidth = 40, MinHeight = 40 }, new Border { MinWidth = 80, MinHeight = 40 }]);

            panel.Measure(new Size(width, double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));

            IEnumerable<Rect> bounds = panel.Children.Select(static child => child.Bounds);
            Assert.Equal([Rect.Parse(first), Rect.Parse(second)], bounds);
            return Task.CompletedTask;
        });
    }
}
