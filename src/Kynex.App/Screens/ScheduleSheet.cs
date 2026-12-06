using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;

namespace Kynex.App.Screens;

/// <summary>
/// The sheet over the weekly schedule. It shows a list of choices, which are the routines to plan on a weekday or the
/// weekdays to move a plan to, or the entry of the reminder time of a plan.
/// </summary>
/// <param name="context">The screen context.</param>
/// <param name="openChanged">Tells the screen that the sheet opens or closes.</param>
internal sealed class ScheduleSheet(ScreenContext context, Action openChanged) : ObservableObject
{
    private Func<TimeOnly?, Task>? _save;

    /// <summary>Gets a value indicating whether the sheet shows.</summary>
    public bool IsOpen
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                openChanged();
            }
        }
    }

    /// <summary>Gets the title of the sheet.</summary>
    public string Title
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the choices of the list.</summary>
    public ObservableCollection<ScheduleChoice> Choices { get; } = [];

    /// <summary>Gets a value indicating whether the list has a choice.</summary>
    public bool HasChoices => Choices.Count > 0;

    /// <summary>Gets a value indicating whether the sheet shows the list and the list is empty.</summary>
    public bool ShowsNoChoices => !EditsTime && Choices.Count == 0;

    /// <summary>Gets a value indicating whether the sheet shows the entry of the reminder time, not a list.</summary>
    public bool EditsTime
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsList));
                OnPropertyChanged(nameof(ShowsNoChoices));
            }
        }
    }

    /// <summary>Gets a value indicating whether the sheet shows a list.</summary>
    public bool ShowsList => !EditsTime;

    /// <summary>Gets or sets the typed reminder time. A change takes the error away.</summary>
    public string TimeText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                TimeError = null;
            }
        }
    } = string.Empty;

    /// <summary>Gets the text that says why the typed time is not a time, or null.</summary>
    public string? TimeError
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasTimeError));
            }
        }
    }

    /// <summary>Gets a value indicating whether the typed time is not a time.</summary>
    public bool HasTimeError => TimeError is not null;

    /// <summary>Gets the command that closes the sheet.</summary>
    public RelayCommand CloseCommand => field ??= new RelayCommand(() => _ = Close());

    /// <summary>Gets the command that saves the typed time. The sheet stays open when the text is not a time.</summary>
    public AsyncCommand SaveTimeCommand => field ??= new AsyncCommand(SaveTimeAsync);

    /// <summary>Gets the command that saves a plan with no reminder.</summary>
    public AsyncCommand ClearTimeCommand => field ??= new AsyncCommand(() => _save is { } save ? save(arg: null) : Task.CompletedTask);

    /// <summary>Shows a list of choices.</summary>
    /// <param name="title">The title.</param>
    /// <param name="choices">The choices.</param>
    public void ShowChoices(string title, IEnumerable<ScheduleChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        Choices.Clear();
        foreach (ScheduleChoice choice in choices)
        {
            Choices.Add(choice);
        }

        _save = null;
        Title = title;
        EditsTime = false;
        OnPropertyChanged(nameof(HasChoices));
        OnPropertyChanged(nameof(ShowsNoChoices));
        IsOpen = true;
    }

    /// <summary>Shows the entry of the reminder time.</summary>
    /// <param name="title">The title.</param>
    /// <param name="current">The time of the plan, or null when it has no reminder.</param>
    /// <param name="save">Saves the time, or null for no reminder.</param>
    public void ShowTime(string title, TimeOnly? current, Func<TimeOnly?, Task> save)
    {
        ArgumentNullException.ThrowIfNull(save);
        Choices.Clear();
        _save = save;
        Title = title;
        TimeText = current is { } time ? context.Formatter.TimeOfDay(time) : string.Empty;
        TimeError = null;
        EditsTime = true;
        OnPropertyChanged(nameof(HasChoices));
        OnPropertyChanged(nameof(ShowsNoChoices));
        IsOpen = true;
    }

    /// <summary>Closes the sheet.</summary>
    /// <returns>True when the sheet showed and now closes.</returns>
    public bool Close()
    {
        bool wasOpen = IsOpen;
        IsOpen = false;
        return wasOpen;
    }

    private Task SaveTimeAsync()
    {
        if (_save is not { } save)
        {
            return Task.CompletedTask;
        }

        if (!ValueFormatter.TryParseReminderTime(TimeText, out TimeOnly time))
        {
            TimeError = context.Formatter.Format(TextKey.SCHEDULE_TIME_INVALID);
            return Task.CompletedTask;
        }

        return save(time);
    }
}
