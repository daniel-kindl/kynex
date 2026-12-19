using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kynex.App.Presentation;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>
/// The view of the correction of a finished workout. The code moves the focus only: into a question or the picker when
/// it opens, back to the form when it closes, and to the move button after a move.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class WorkoutCorrectionView : UserControl
{
    private WorkoutCorrectionViewModel? _screen;

    /// <summary>Initializes a new instance of the <see cref="WorkoutCorrectionView"/> class.</summary>
    public WorkoutCorrectionView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as WorkoutCorrectionViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(WorkoutCorrectionViewModel.ShowsForm), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
        else if (string.Equals(e.PropertyName, nameof(WorkoutCorrectionViewModel.FocusRequest), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(FocusActivity, DispatcherPriority.Loaded);
        }
    }

    /// <summary>A move makes new rows. The focus goes to the same move button of the same activity.</summary>
    private void FocusActivity()
    {
        if (_screen?.FocusRequest is not { } request
            || _screen.Activities.FirstOrDefault(item => item.ActivityId == request.ActivityId) is not { } activity)
        {
            return;
        }

        AsyncCommand command = request.Action == ActivityAction.MoveUp ? activity.MoveUpCommand : activity.MoveDownCommand;
        _ = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => ReferenceEquals(button.Command, command))?.Focus(NavigationMethod.Unspecified);
    }

    private void MoveFocus()
    {
        Control? target = _screen switch
        {
            { HasConfirmation: true } => CancelQuestion,
            { IsPickerOpen: true } => PickerView.InitialFocus,
            _ => this.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled),
        };
        _ = target?.Focus(NavigationMethod.Unspecified);
    }
}
