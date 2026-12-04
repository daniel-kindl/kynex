using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Kynex.Android.Smoke;

/// <summary>Shows each smoke check result as it arrives.</summary>
public sealed class SmokeView : UserControl
{
    private readonly StackPanel _results = new() { Spacing = 8, Margin = new Avalonia.Thickness(16) };

    public SmokeView()
    {
        _results.Children.Add(new TextBlock { Text = "Kynex host smoke checks", FontSize = 22, FontWeight = FontWeight.SemiBold });
        Content = new ScrollViewer { Content = _results };
        foreach (SmokeResult result in SmokeReport.Results)
        {
            Add(result);
        }

        SmokeReport.Reported += result => Dispatcher.UIThread.Post(() => Add(result));
    }

    private void Add(SmokeResult result) =>
        _results.Children.Add(new TextBlock
        {
            Text = $"{result.Outcome}  {result.Check}  {result.Detail}",
            TextWrapping = TextWrapping.Wrap,
        });
}
