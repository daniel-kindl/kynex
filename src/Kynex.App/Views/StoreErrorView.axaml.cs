using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>The view that shows when the store does not open. It has no code apart from its markup.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
internal sealed partial class StoreErrorView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="StoreErrorView"/> class.</summary>
    public StoreErrorView()
    {
        InitializeComponent();
    }
}
