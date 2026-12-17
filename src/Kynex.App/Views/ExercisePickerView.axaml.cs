using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>
/// The view of the exercise picker. The active workout, the correction and the routine editor share it. The code gives
/// the control that takes the focus, so that each screen can put the focus there.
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

    /// <summary>
    /// Gets the control that takes the focus when the picker opens: the close button. The search box does not take it,
    /// so the keyboard opens only when the user taps the search box.
    /// </summary>
    internal Button InitialFocus => CloseButton;
}
