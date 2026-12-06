using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>The view of a screen. It has no code apart from its markup.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ProgressChartView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ProgressChartView"/> class.</summary>
    public ProgressChartView()
    {
        InitializeComponent();
    }
}
