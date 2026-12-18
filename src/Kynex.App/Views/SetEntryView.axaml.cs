using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>The steppers and inputs of one strength set. The current set and an open done set share this view.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class SetEntryView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="SetEntryView"/> class.</summary>
    public SetEntryView()
    {
        InitializeComponent();
    }
}
