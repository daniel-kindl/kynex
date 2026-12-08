using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>The frame of the app. It moves the clock values once a second and puts focus on each new screen.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
internal sealed partial class ShellView : UserControl
{
    /// <summary>The x:Name that a screen view gives to the control that takes focus first.</summary>
    private const string INITIAL_FOCUS = "InitialFocus";

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>Initializes a new instance of the <see cref="ShellView"/> class.</summary>
    public ShellView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => (DataContext as ShellViewModel)?.Tick();
        Screen.PropertyChanged += (_, e) =>
        {
            if (e.Property == ContentProperty)
            {
                Dispatcher.UIThread.Post(FocusScreen, DispatcherPriority.Loaded);
            }
        };
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    /// Puts focus on the control of the item that the screen names as its focus target, else on the control named
    /// <see cref="INITIAL_FOCUS"/>, else on the first control that takes focus. A list that builds only the rows on the
    /// screen first scrolls the row of the item into view, so that its control exists.
    /// </summary>
    private void FocusScreen()
    {
        object? item = (DataContext as ShellViewModel)?.Navigator.Current.FocusTarget;
        Control? target = (item is null ? null : FindItemButton(item) ?? ScrollIntoView(item))
            ?? Screen.GetVisualDescendants().OfType<Control>().FirstOrDefault(static control => string.Equals(control.Name, INITIAL_FOCUS, StringComparison.Ordinal) && control.IsEffectivelyVisible)
            ?? Screen.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(static element => element.Focusable && element.IsEffectivelyVisible && element.IsEffectivelyEnabled) as Control;
        _ = target?.Focus(NavigationMethod.Unspecified);
    }

    private Button? FindItemButton(object item)
    {
        return Screen.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => ReferenceEquals(button.DataContext, item) && button.IsEffectivelyVisible);
    }

    private Button? ScrollIntoView(object item)
    {
        if (Screen.GetVisualDescendants().OfType<ItemsControl>().FirstOrDefault(list => list.Items.Contains(item)) is not { } list)
        {
            return null;
        }

        list.ScrollIntoView(item);
        list.UpdateLayout();
        return FindItemButton(item);
    }
}
