using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The working sets of each muscle group in one week (R11). It opens on the week of today and goes back to the week of
/// the first workout. Each count comes from the stored sets when the page shows.
/// </summary>
internal sealed class MuscleSetsViewModel : Screen
{
    private const int DAYS = 7;

    private IReadOnlyList<ActivitySetCount> _activities = [];
    private DateOnly _monday;
    private DateOnly _first;
    private DateOnly _last;

    /// <summary>Initializes a new instance of the <see cref="MuscleSetsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public MuscleSetsViewModel(ScreenContext context)
        : base(context)
    {
        BackCommand = CreateBackCommand();
        PreviousCommand = new AsyncCommand(() => MoveAsync(-DAYS), () => _monday > _first);
        NextCommand = new AsyncCommand(() => MoveAsync(DAYS), () => _monday < _last);
    }

    /// <summary>Gets the command that goes back to History.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that shows the week before.</summary>
    public AsyncCommand PreviousCommand { get; }

    /// <summary>Gets the command that shows the week after.</summary>
    public AsyncCommand NextCommand { get; }

    /// <summary>Gets the first and the last day of the week.</summary>
    public string WeekText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets each muscle group with its sets, the most sets first.</summary>
    public IReadOnlyList<MuscleRow> Rows
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>Gets a value indicating whether the page has its counts.</summary>
    public bool HasRows
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            _activities = await Context.Services.Sessions.Progress.ReadSetCountsAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        // A workout can start after today when the clock of the device went back. Its week stays in reach.
        TimeZoneInfo zone = Context.TimeZone;
        _monday = MuscleWeek.MondayOf(SessionText.Today(Context));
        DateOnly[] weeks = [_monday, .. _activities.Select(activity => MuscleWeek.MondayOf(activity, zone))];
        _first = weeks.Min();
        _last = weeks.Max();
        Status = null;
        Show();
    }

    private Task MoveAsync(int days)
    {
        _monday = _monday.AddDays(days);
        Show();
        return Task.CompletedTask;
    }

    private void Show()
    {
        DateOnly today = SessionText.Today(Context);
        WeekText = Context.Formatter.Format(
            TextKey.TIME_RANGE,
            Context.Formatter.ShortDate(_monday, today),
            Context.Formatter.ShortDate(_monday.AddDays(DAYS - 1), today));
        IReadOnlyList<MuscleSetCount> counts = MuscleWeek.Count(_activities, _monday, Context.TimeZone);
        int maximum = Math.Max(1, counts[0].Sets);
        Rows = [.. counts.Select(count => new MuscleRow(Context.Formatter.Format(TextKey.Muscle(count.Muscle)), Context.Formatter.Count(count.Sets), count.Sets, maximum))];
        HasRows = true;
        PreviousCommand.RaiseCanExecuteChanged();
        NextCommand.RaiseCanExecuteChanged();
    }
}
