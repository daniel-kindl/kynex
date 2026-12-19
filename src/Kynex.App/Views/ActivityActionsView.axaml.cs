using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>The ⋮ menu of an exercise row. The workout sheet, the routine editor and Edit workout share it.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ActivityActionsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ActivityActionsView"/> class.</summary>
    public ActivityActionsView()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets a value indicating whether the menu hides Move up and Move down, as while a set is open.</summary>
    [GeneratedStyledProperty]
    public partial bool HidesMove { get; set; }
}
