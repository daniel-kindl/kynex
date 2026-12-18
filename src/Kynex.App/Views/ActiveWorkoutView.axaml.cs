using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>
/// The view of the active workout. The code moves the focus only: into a question, the picker or the workout sheet when it opens, and
/// back to the workout when it closes.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ActiveWorkoutView : UserControl
{
    private ActiveWorkoutViewModel? _screen;
    private bool _sheetClosed;

    /// <summary>Initializes a new instance of the <see cref="ActiveWorkoutView"/> class.</summary>
    public ActiveWorkoutView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as ActiveWorkoutViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.IsSheetOpen), StringComparison.Ordinal) && _screen is { IsSheetOpen: false })
        {
            // The focus goes back to the title that opened the sheet.
            _sheetClosed = true;
        }

        if (string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.ShowsWorkout), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.IsSheetOpen), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
    }

    private void MoveFocus()
    {
        Control? target = _screen switch
        {
            { HasConfirmation: true } => CancelQuestion,
            { IsPickerOpen: true } => PickerView.InitialFocus,
            { IsSheetOpen: true } => SheetClose,
            _ when _sheetClosed => this.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => button.Classes.Contains("title") && button.IsEffectivelyVisible && button.IsEffectivelyEnabled),
            _ => this.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled),
        };
        _sheetClosed = false;
        _ = target?.Focus(NavigationMethod.Unspecified);
    }
}
