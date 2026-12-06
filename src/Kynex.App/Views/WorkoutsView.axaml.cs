using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>
/// The view of Workouts. The code moves the focus only: into the name sheet when it opens, and back to New routine when
/// it closes (AC-060).
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class WorkoutsView : UserControl
{
    private WorkoutsViewModel? _screen;

    /// <summary>Initializes a new instance of the <see cref="WorkoutsView"/> class.</summary>
    public WorkoutsView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as WorkoutsViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(WorkoutsViewModel.ShowsList), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
    }

    private void MoveFocus()
    {
        if (_screen is { NameSheet.IsOpen: true })
        {
            NameSheetView.FocusName();
        }
        else if (NewRoutineButton.IsEffectivelyVisible)
        {
            _ = NewRoutineButton.Focus(NavigationMethod.Unspecified);
        }
    }
}
