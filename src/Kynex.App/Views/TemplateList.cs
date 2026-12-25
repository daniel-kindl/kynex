using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Kynex.App.Views;

/// <summary>
/// A stack that builds its template once for each item, for a short read-only list. An <see cref="ItemsControl"/> also
/// makes a container for each item, which is a large part of the time to open a page with many short lines. A new list
/// builds each control again, so a list that changes while it shows belongs in an <see cref="ItemsControl"/>.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "StackPanel brings the levels from Avalonia. The list adds no level of its own.")]
public sealed partial class TemplateList : StackPanel
{
    /// <summary>Gets or sets the items, in order. Each is the data context of its control.</summary>
    [GeneratedStyledProperty]
    public partial IReadOnlyList<object>? Items { get; set; }

    /// <summary>Gets or sets the template of an item.</summary>
    [GeneratedStyledProperty]
    public partial IDataTemplate? ItemTemplate { get; set; }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == ItemsProperty || change.Property == ItemTemplateProperty)
        {
            Build();
        }
    }

    private void Build()
    {
        Children.Clear();
        if (Items is not { } items || ItemTemplate is not { } template)
        {
            return;
        }

        List<Control> controls = [with(items.Count)];
        foreach (object item in items)
        {
            if (template.Build(item) is { } control)
            {
                control.DataContext = item;
                controls.Add(control);
            }
        }

        Children.AddRange(controls);
    }
}
