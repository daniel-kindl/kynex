using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A weekday of the weekly schedule with the routines that the user planned on it.</summary>
/// <param name="day">The weekday.</param>
/// <param name="name">The name of the weekday.</param>
/// <param name="addName">The text that a screen reader reads for the add button.</param>
/// <param name="addCommand">Asks which routine to plan on the weekday.</param>
internal sealed class ScheduleDay(DayOfWeek day, string name, string addName, AsyncCommand addCommand) : ObservableObject
{
    /// <summary>Gets the weekday.</summary>
    public DayOfWeek Day { get; } = day;

    /// <summary>Gets the name of the weekday.</summary>
    public string Name { get; } = name;

    /// <summary>Gets the text that a screen reader reads for the add button.</summary>
    public string AddName { get; } = addName;

    /// <summary>Gets the command that asks which routine to plan on the weekday.</summary>
    public AsyncCommand AddCommand { get; } = addCommand;

    /// <summary>Gets the planned routines of the weekday, in time order.</summary>
    public ObservableCollection<ScheduleItem> Items { get; } = [];

    /// <summary>Gets a value indicating whether nothing is planned on the weekday.</summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Replaces the planned routines of the weekday.</summary>
    /// <param name="items">The planned routines.</param>
    public void Replace(IEnumerable<ScheduleItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items.Clear();
        foreach (ScheduleItem item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(nameof(IsEmpty));
    }
}
