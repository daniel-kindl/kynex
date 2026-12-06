using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>
/// The view of the exercise picker. The active workout, the correction and the routine editor share it. The code gives
/// the search box only, so that each screen can put the focus in it.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ExercisePickerView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ExercisePickerView"/> class.</summary>
    public ExercisePickerView()
    {
        InitializeComponent();
    }

    /// <summary>Gets the search box, which takes the focus when the picker opens.</summary>
    internal TextBox SearchField => SearchBox;
}
