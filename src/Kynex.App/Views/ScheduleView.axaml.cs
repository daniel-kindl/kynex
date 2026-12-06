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
/// The view of the weekly schedule. The code moves the focus only: into the sheet or the question when it opens, and
/// back to the schedule when it closes (AC-060).
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ScheduleView : UserControl
{
    private ScheduleViewModel? _screen;

    /// <summary>Initializes a new instance of the <see cref="ScheduleView"/> class.</summary>
    public ScheduleView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as ScheduleViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(ScheduleViewModel.ShowsSchedule), StringComparison.Ordinal))
        {
            Dispatcher.UIThread.Post(MoveFocus, DispatcherPriority.Loaded);
        }
    }

    private void MoveFocus()
    {
        Control? target = _screen switch
        {
            { HasConfirmation: true } => CancelQuestion,
            { Sheet.IsOpen: true, Sheet.EditsTime: true } => TimeBox,
            { Sheet.IsOpen: true } => this.GetVisualDescendants().OfType<Button>().FirstOrDefault(static button => button.Classes.Contains("row") && button.IsEffectivelyVisible && button.IsEffectivelyEnabled) ?? CloseSheet,
            _ => InitialFocus,
        };
        _ = target?.Focus(NavigationMethod.Unspecified);
    }
}
