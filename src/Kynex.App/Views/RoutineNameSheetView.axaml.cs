using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;

namespace Kynex.App.Views;

/// <summary>The view of the sheet that asks for the name of a routine. The code moves the focus only.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class RoutineNameSheetView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="RoutineNameSheetView"/> class.</summary>
    public RoutineNameSheetView()
    {
        InitializeComponent();
    }

    /// <summary>Puts the focus in the name box.</summary>
    internal void FocusName()
    {
        _ = NameBox.Focus(NavigationMethod.Unspecified);
    }
}
