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
/// The view of the Progress tab. The code gives the list its sections and moves the focus to the choice that the screen
/// names, for example the first exercise that More shows (AC-060).
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class ProgressView : UserControl
{
    private ProgressViewModel? _screen;

    /// <summary>Initializes a new instance of the <see cref="ProgressView"/> class.</summary>
    public ProgressView()
    {
        InitializeComponent();
        VirtualTabNavigation.Attach(Sections);
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        _screen?.PropertyChanged -= OnScreenChanged;
        _screen = DataContext as ProgressViewModel;
        _screen?.PropertyChanged += OnScreenChanged;
        Sections.ItemsSource = _screen is null ? null : ProgressSections.Of(_screen);
        base.OnDataContextChanged(e);
    }

    private void OnScreenChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(ProgressViewModel.FocusChoice), StringComparison.Ordinal) && _screen?.FocusChoice is { } choice)
        {
            Dispatcher.UIThread.Post(() => MoveFocus(choice), DispatcherPriority.Loaded);
        }
    }

    private void MoveFocus(ProgressChoice choice)
    {
        RadioButton? target = this.GetVisualDescendants().OfType<RadioButton>().FirstOrDefault(button => ReferenceEquals(button.DataContext, choice) && button.IsEffectivelyVisible);
        _ = target?.Focus(NavigationMethod.Unspecified);
    }
}
