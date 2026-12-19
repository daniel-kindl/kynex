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
/// back to the workout when it closes. It also scrolls a running timed-set ring, and the next set after a completed one, into view.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ActiveWorkoutView : UserControl
{
    private ActiveWorkoutViewModel? _screen;
    private bool _sheetClosed;
    private Guid? _openedSetId;
    private Guid? _loggedExercise;
    private int _loggedSets;

    /// <summary>Initializes a new instance of the <see cref="ActiveWorkoutView"/> class.</summary>
    public ActiveWorkoutView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen?.Timed.PropertyChanged -= OnTimedChanged;
        _screen = DataContext as ActiveWorkoutViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        _screen?.Timed.PropertyChanged += OnTimedChanged;
        // A view made again, such as after the sensor screen, starts from the sets already done, so the next set scrolls.
        _loggedExercise = _screen?.Selected?.ActivityId;
        _loggedSets = _screen?.Selected?.Sets.Count ?? 0;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.IsSheetOpen), StringComparison.Ordinal) && _screen is { IsSheetOpen: false })
        {
            // The focus goes back to the title that opened the sheet.
            _sheetClosed = true;
        }

        if (string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.OpenSet), StringComparison.Ordinal))
        {
            // A set that opens takes the focus into its editor. When it closes, the focus goes back to its row.
            Guid? closed = _screen?.OpenSet is null ? _openedSetId : null;
            _openedSetId = _screen?.OpenSet?.SetId;
            Dispatcher.UIThread.Post(() => MoveFocusForSet(_openedSetId, closed), DispatcherPriority.Loaded);
        }

        if (string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.EntryTitle), StringComparison.Ordinal))
        {
            ScrollToNextSet();
        }

        if (string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.ShowsWorkout), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(ActiveWorkoutViewModel.IsSheetOpen), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
    }

    private void ScrollToNextSet()
    {
        // Each done set adds a row above the current set, so the card moves down. After a set of the same exercise
        // is done, the card scrolls into view above the bottom bar. An edit or another exercise leaves the scroll as it is.
        Guid? exercise = _screen?.Selected?.ActivityId;
        int sets = _screen?.Selected?.Sets.Count ?? 0;
        bool added = exercise is not null && exercise == _loggedExercise && sets > _loggedSets;
        _loggedExercise = exercise;
        _loggedSets = sets;
        if (added)
        {
            Dispatcher.UIThread.Post(CurrentSet.BringIntoView, DispatcherPriority.Loaded);
        }
    }

    private void OnTimedChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(TimedSetPanel.ShowsRing), StringComparison.Ordinal) && _screen is { Timed.ShowsRing: true })
        {
            // In a short window, such as a phone in landscape, the ring starts below the fold. A running ring scrolls into view.
            Dispatcher.UIThread.Post(RingBox.BringIntoView, DispatcherPriority.Loaded);
        }
    }

    private void MoveFocusForSet(Guid? opened, Guid? closed)
    {
        Button? target = null;
        if (opened is { } open)
        {
            target = this.GetVisualDescendants().OfType<Border>().FirstOrDefault(border => border.IsEffectivelyVisible && border.DataContext is SetItem { IsOpen: true } item && item.SetId == open)
                ?.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => button.Classes.Contains("stepper") && button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
        }
        else if (closed is { } close)
        {
            target = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Classes.Contains("row") && button.IsEffectivelyVisible && button.IsEffectivelyEnabled && button.DataContext is SetItem item && item.SetId == close);
        }

        _ = target?.Focus(NavigationMethod.Unspecified);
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
