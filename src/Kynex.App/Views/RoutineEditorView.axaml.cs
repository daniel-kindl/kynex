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
/// The view of the routine editor. The code moves the focus only: into a question, the name sheet or the picker when it
/// opens, and back to the last control of the editor that had the focus when it closes (AC-060). When that control is
/// gone, for example after a remove, the focus goes to Back. After a move or a select, the focus goes to the same action
/// of the same activity. A message next to an input or an action scrolls into view. The rest saves when its field loses
/// the focus or on Enter.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class RoutineEditorView : UserControl
{
    private RoutineEditorViewModel? _screen;
    private Control? _lastFocused;
    private string? _restOnFocus;

    /// <summary>Initializes a new instance of the <see cref="RoutineEditorView"/> class.</summary>
    public RoutineEditorView()
    {
        InitializeComponent();
        Editor.GotFocus += (_, e) => _lastFocused = e.Source as Control;
        RestBox.GotFocus += (_, _) => _restOnFocus = RestBox.Text;
        RestBox.LostFocus += (_, _) => SaveRestWhenChanged();
        RestBox.KeyDown += OnRestKeyDown;
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as RoutineEditorViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(RoutineEditorViewModel.ShowsEditor), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
        else if (string.Equals(e.PropertyName, nameof(RoutineEditorViewModel.FocusRequest), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(FocusActivity, DispatcherPriority.Loaded);
        }
        else if (string.Equals(e.PropertyName, nameof(RoutineEditorViewModel.HasTargetStatus), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(RoutineEditorViewModel.HasRestStatus), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(RoutineEditorViewModel.HasDeleteStatus), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(ShowMessage, DispatcherPriority.Loaded);
        }
    }

    /// <summary>The rest has no save button: Enter saves it.</summary>
    /// <param name="sender">The rest field.</param>
    /// <param name="e">The key.</param>
    private void OnRestKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SaveRestWhenChanged();
        }
    }

    /// <summary>Saves the rest when its text changed since the field got the focus, so a plain visit writes nothing.</summary>
    private void SaveRestWhenChanged()
    {
        if (_screen is null || string.Equals(RestBox.Text, _restOnFocus, StringComparison.Ordinal))
        {
            return;
        }

        _restOnFocus = RestBox.Text;
        if (_screen.SaveRestCommand.CanExecute(parameter: null))
        {
            _screen.SaveRestCommand.Execute(parameter: null);
        }
    }

    /// <summary>A move or a select makes new rows. The focus goes to the same action of the same activity.</summary>
    private void FocusActivity()
    {
        if (_screen?.FocusRequest is not { } request
            || _screen.Activities.FirstOrDefault(item => item.ActivityId == request.ActivityId) is not { } activity)
        {
            return;
        }

        AsyncCommand command = request.Action switch
        {
            ActivityAction.Select => activity.SelectCommand,
            ActivityAction.MoveUp => activity.MoveUpCommand,
            ActivityAction.MoveDown => activity.MoveDownCommand,
            _ => activity.SelectCommand,
        };
        _ = Editor.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => ReferenceEquals(button.Command, command))?.Focus(NavigationMethod.Unspecified);
    }

    /// <summary>Scrolls a message next to an input or an action into view.</summary>
    private void ShowMessage()
    {
        Control? message = _screen switch
        {
            { HasTargetStatus: true } => TargetStatusBox,
            { HasRestStatus: true } => RestStatusBox,
            { HasDeleteStatus: true } => DeleteStatusBox,
            _ => null,
        };
        message?.BringIntoView();
    }

    private void MoveFocus()
    {
        switch (_screen)
        {
            case { HasConfirmation: true }:
                _ = CancelQuestion.Focus(NavigationMethod.Unspecified);
                return;
            case { NameSheet.IsOpen: true }:
                NameSheetView.FocusName();
                return;
            case { IsPickerOpen: true }:
                _ = PickerView.InitialFocus.Focus(NavigationMethod.Unspecified);
                return;
            default:
                Control target = _lastFocused is { IsEffectivelyVisible: true } && _lastFocused.GetVisualAncestors().Contains(Editor) ? _lastFocused : InitialFocus;
                _ = target.Focus(NavigationMethod.Unspecified);
                return;
        }
    }
}
