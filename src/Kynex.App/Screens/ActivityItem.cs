using System;
using System.Collections.Generic;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>An activity of the active workout: a strength exercise or a cardio block.</summary>
/// <param name="activityId">The activity.</param>
/// <param name="name">The exercise name or the cardio kind.</param>
/// <param name="detail">The number of sets, which an icon labels, or the cardio state.</param>
/// <param name="detailName">The accessible name of the detail, for example "Sets 2", or null when the detail names itself.</param>
/// <param name="isCardio">True for a cardio activity.</param>
/// <param name="sets">The recorded sets.</param>
/// <param name="names">The accessible names of the actions: select, move up, move down and remove.</param>
/// <param name="commands">The select, move up, move down and remove commands.</param>
internal sealed class ActivityItem(
    Guid activityId,
    string name,
    string detail,
    string? detailName,
    bool isCardio,
    IReadOnlyList<SetItem> sets,
    (string Select, string MoveUp, string MoveDown, string Remove) names,
    (AsyncCommand Select, AsyncCommand MoveUp, AsyncCommand MoveDown, AsyncCommand Remove) commands) : ObservableObject
{
    /// <summary>Gets the activity.</summary>
    public Guid ActivityId { get; } = activityId;

    /// <summary>Gets the exercise name or the cardio kind.</summary>
    public string Name { get; } = name;

    /// <summary>Gets the number of sets, or the cardio state.</summary>
    public string Detail { get; } = detail;

    /// <summary>Gets the accessible name of the detail, for example "Sets 2", or null when the detail names itself.</summary>
    public string? DetailName { get; } = detailName;

    /// <summary>Gets a value indicating whether the activity is cardio.</summary>
    public bool IsCardio { get; } = isCardio;

    /// <summary>Gets a value indicating whether the activity is a cardio block that stopped. A strength exercise is never done, because it always allows another set.</summary>
    public bool IsDone { get; init; }

    /// <summary>Gets the number of planned sets (targets) of the activity. It is 0 when nothing is planned.</summary>
    public int TargetCount { get; init; }

    /// <summary>Gets a value indicating whether the plain sets icon shows before the detail. A progress text names the sets itself.</summary>
    public bool ShowsSetsIcon => !IsCardio && TargetCount == 0;

    /// <summary>Gets a value indicating whether all planned sets are recorded.</summary>
    public bool IsPlanDone => TargetCount > 0 && Sets.Count >= TargetCount;

    /// <summary>Gets the recorded sets.</summary>
    public IReadOnlyList<SetItem> Sets { get; } = sets;

    /// <summary>Gets or sets a value indicating whether the activity is the current one.</summary>
    public bool IsSelected
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Gets the accessible name of the select action.</summary>
    public string SelectName { get; } = names.Select;

    /// <summary>Gets the accessible name of the move up action.</summary>
    public string MoveUpName { get; } = names.MoveUp;

    /// <summary>Gets the accessible name of the move down action.</summary>
    public string MoveDownName { get; } = names.MoveDown;

    /// <summary>Gets the accessible name of the remove action.</summary>
    public string RemoveName { get; } = names.Remove;

    /// <summary>Gets the command that makes the activity the current one.</summary>
    public AsyncCommand SelectCommand { get; } = commands.Select;

    /// <summary>Gets the command that moves the activity one place up.</summary>
    public AsyncCommand MoveUpCommand { get; } = commands.MoveUp;

    /// <summary>Gets the command that moves the activity one place down.</summary>
    public AsyncCommand MoveDownCommand { get; } = commands.MoveDown;

    /// <summary>Gets or sets a value indicating whether the menu of the activity shows its actions.</summary>
    public bool IsActionsOpen
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Gets the accessible name of the button that opens the menu of the activity.</summary>
    public string ActionsName { get; init; } = string.Empty;

    /// <summary>Gets the command that opens or closes the menu of the activity.</summary>
    public AsyncCommand ToggleActionsCommand { get; init; } = new(() => System.Threading.Tasks.Task.CompletedTask);

    /// <summary>Opens the menu of one activity and closes the menu of each other one. A second tap closes it.</summary>
    /// <param name="items">The activities of the list.</param>
    /// <param name="activityId">The activity whose menu was tapped.</param>
    /// <returns>The activity whose menu is open, or null when none is.</returns>
    public static Guid? ToggleActions(IEnumerable<ActivityItem> items, Guid activityId)
    {
        Guid? open = null;
        foreach (ActivityItem item in items)
        {
            item.IsActionsOpen = item.ActivityId == activityId && !item.IsActionsOpen;
            if (item.IsActionsOpen)
            {
                open = item.ActivityId;
            }
        }

        return open;
    }

    /// <summary>Gets the command that asks to remove the activity.</summary>
    public AsyncCommand RemoveCommand { get; } = commands.Remove;
}
