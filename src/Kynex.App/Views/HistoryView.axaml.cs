using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>The view of the workout history. It connects the keyboard navigation of its list.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class HistoryView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="HistoryView"/> class.</summary>
    public HistoryView()
    {
        InitializeComponent();
        VirtualTabNavigation.Attach(RowList);
    }
}
