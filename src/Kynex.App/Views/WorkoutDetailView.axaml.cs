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
/// The view of the summary and the detail of a finished workout. The code moves the focus only: into the delete
/// question or the name sheet when it opens, and back to the button that opened it when it closes.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class WorkoutDetailView : UserControl
{
    /// <summary>The x:Name of the button that takes the focus in the delete question. The question is built when it first shows.</summary>
    private const string CANCEL_QUESTION = "CancelQuestion";

    private WorkoutDetailViewModel? _screen;
    private Control? _opener;

    /// <summary>Initializes a new instance of the <see cref="WorkoutDetailView"/> class.</summary>
    public WorkoutDetailView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as WorkoutDetailViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(WorkoutDetailViewModel.ShowsDetail), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
    }

    private void MoveFocus()
    {
        switch (_screen)
        {
            case { HasConfirmation: true }:
                _opener = DeleteButton;
                _ = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => string.Equals(button.Name, CANCEL_QUESTION, StringComparison.Ordinal))?.Focus(NavigationMethod.Unspecified);
                return;
            case { NameSheet.IsOpen: true }:
                _opener = SaveAsRoutineButton;
                this.GetVisualDescendants().OfType<RoutineNameSheetView>().FirstOrDefault()?.FocusName();
                return;
            default:
                Control? target = _opener is { IsEffectivelyVisible: true } ? _opener : this.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
                _opener = null;
                _ = target?.Focus(NavigationMethod.Unspecified);
                if (_screen is { HasSavedText: true })
                {
                    // The focus scrolled the saved button into view, which moved the title and the saved text out of view. They stay in view.
                    DetailScroll.ScrollToHome();
                }

                return;
        }
    }
}
