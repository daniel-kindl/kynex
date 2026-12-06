using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The detail of a finished workout, or its summary right after Finish. Values show in the display unit. A value that
/// was not recorded shows as absent, and the heart rate shows no number without sensor data. The detail from History
/// opens the correction, and it deletes the workout after a question (R-013).
/// </summary>
internal sealed class WorkoutDetailViewModel : Screen
{
    private (string Date, string Start) _when = (string.Empty, string.Empty);

    /// <summary>Initializes a new instance of the <see cref="WorkoutDetailViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="sessionId">The finished session.</param>
    /// <param name="isSummary">True for the summary after Finish.</param>
    public WorkoutDetailViewModel(ScreenContext context, Guid sessionId, bool isSummary)
        : base(context)
    {
        SessionId = sessionId;
        IsSummary = isSummary;
        DoneCommand = new AsyncCommand(Context.Navigator.ShowHomeAsync);
        BackCommand = CreateBackCommand();
        EditCommand = new AsyncCommand(() => Context.Navigator.ShowCorrectionAsync(SessionId));
        DeleteCommand = new AsyncCommand(AskDeleteAsync);
        HeartRate = new WorkoutHeartRate(context, sessionId, canRecalculate: !isSummary);
        RepeatCommand = new AsyncCommand(async () => Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.RepeatAsync(SessionId, ScreenContext.NoCancel), Context).ConfigureAwait(true));
        NameSheet = new RoutineNameSheet(context, OnOverlayChanged);
        SaveAsRoutineCommand = new AsyncCommand(AskRoutineNameAsync);
    }

    /// <summary>Gets the session.</summary>
    public Guid SessionId { get; }

    /// <summary>Gets a value indicating whether the screen is the summary after Finish.</summary>
    public bool IsSummary { get; }

    /// <summary>Gets a value indicating whether the screen is the detail that History opened.</summary>
    public bool IsDetail => !IsSummary;

    /// <summary>Gets the title: Workout finished, or the date of the workout.</summary>
    public string TitleText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the date, the start time, the end time and the paused time.</summary>
    public ObservableCollection<DetailLine> Overview { get; } = [];

    /// <summary>Gets the notes of the workout, or an empty text.</summary>
    public string NotesText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the workout has notes.</summary>
    public bool HasNotes
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the active time of the workout.</summary>
    public string DurationText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the number of exercises and sets.</summary>
    public string SizeText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the heart rate of the workout: coverage, average, peak and zone times.</summary>
    public WorkoutHeartRate HeartRate { get; }

    /// <summary>Gets the activities in order.</summary>
    public ObservableCollection<DetailActivity> Activities { get; } = [];

    /// <summary>Gets the command that goes Home after the summary.</summary>
    public AsyncCommand DoneCommand { get; }

    /// <summary>Gets the command that goes back to History.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that opens the correction of the workout.</summary>
    public AsyncCommand EditCommand { get; }

    /// <summary>Gets the command that asks to delete the workout.</summary>
    public AsyncCommand DeleteCommand { get; }

    /// <summary>Gets the command that starts a new workout that repeats this one (AC-006).</summary>
    public AsyncCommand RepeatCommand { get; }

    /// <summary>Gets the command that asks for a name and saves the workout as a new routine (UC-02).</summary>
    public AsyncCommand SaveAsRoutineCommand { get; }

    /// <summary>Gets the sheet that asks for the name of the new routine.</summary>
    public RoutineNameSheet NameSheet { get; }

    /// <summary>Gets the text that says that Kynex saved the workout as a routine, or null.</summary>
    public string? SavedText
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasSavedText));
            }
        }
    }

    /// <summary>Gets a value indicating whether the text about the saved routine shows.</summary>
    public bool HasSavedText => SavedText is not null;

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnOverlayChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets a value indicating whether the detail shows: no question and no sheet covers it.</summary>
    public bool ShowsDetail => !HasOverlay;

    /// <inheritdoc/>
    public override bool HasOverlay => Confirmation is not null || NameSheet.IsOpen;

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        WorkoutProgress? progress;
        DisplayUnits units;
        try
        {
            units = await Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            progress = await Context.Services.Sessions.Progress.FindAsync(SessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        if (progress is null)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Show(progress.Session, units);
        HeartRate.Show(progress);
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is null)
        {
            return NameSheet.Close();
        }

        Confirmation = null;
        return true;
    }

    /// <summary>Gives the text for the outcome of a routine command, or null when the store applied it.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="outcome">The outcome.</param>
    /// <returns>The status text, or null.</returns>
    internal static string? RoutineStatus(ScreenContext context, RoutineCommandOutcome outcome)
    {
        return outcome switch
        {
            RoutineCommandOutcome.Applied => null,
            RoutineCommandOutcome.StoreFailed => context.Formatter.Format(TextKey.STATUS_SAVE_FAILED),
            RoutineCommandOutcome.Scheduled => context.Formatter.Format(TextKey.ROUTINE_SCHEDULED),
            RoutineCommandOutcome.NotFound
                or RoutineCommandOutcome.UnknownActivity
                or RoutineCommandOutcome.DuplicateIdentifier
                or RoutineCommandOutcome.FormMismatch
                or RoutineCommandOutcome.InvalidPosition
                or RoutineCommandOutcome.UnknownExercise
                or RoutineCommandOutcome.ArchivedExercise
                or RoutineCommandOutcome.UnknownSession
                or RoutineCommandOutcome.InvalidState => context.Formatter.Format(TextKey.STATUS_ROUTINE_NOT_APPLIED),
            _ => context.Formatter.Format(TextKey.STATUS_ROUTINE_NOT_APPLIED),
        };
    }

    private void OnOverlayChanged()
    {
        OnPropertyChanged(nameof(HasOverlay));
        OnPropertyChanged(nameof(ShowsDetail));
    }

    private Task AskRoutineNameAsync()
    {
        string title = Context.Formatter.Format(TextKey.SAVE_AS_ROUTINE);
        NameSheet.Show(title, Context.Formatter.Format(TextKey.SAVE_ROUTINE), string.Empty, SaveAsRoutineAsync);
        return Task.CompletedTask;
    }

    /// <summary>Saves the workout as a new routine. The workout does not change.</summary>
    /// <param name="name">The name of the routine.</param>
    /// <returns>Null when the store saved the routine, else the text of the error.</returns>
    private async Task<string?> SaveAsRoutineAsync(string name)
    {
        Guid routineId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        RoutineCommandOutcome outcome = (await Context.Services.Routines.SaveSessionAsRoutineAsync(SessionId, routineId, name, ScreenContext.NoCancel).ConfigureAwait(true)).Outcome;
        string? error = RoutineStatus(Context, outcome);
        if (error is null)
        {
            SavedText = Context.Formatter.Format(TextKey.ROUTINE_SAVED, name);
        }

        return error;
    }

    /// <summary>
    /// Asks to delete the workout. Confirm deletes it with its sets and its heart rate ledger, keeps a tombstone and goes
    /// back to History. Cancel and back change nothing.
    /// </summary>
    /// <returns>A task that completes when the question shows.</returns>
    private Task AskDeleteAsync()
    {
        Confirmation = Confirmation.Destructive(
            Context.Formatter.Format(TextKey.DELETE_WORKOUT_TITLE, _when.Date, _when.Start),
            Context.Formatter.Format(TextKey.DELETE_WORKOUT_MESSAGE),
            Context.Formatter.Format(TextKey.CONFIRM_DELETE_WORKOUT),
            Context.Formatter.Format(TextKey.CANCEL),
            () => Confirmation = null,
            DeleteAsync);
        return Task.CompletedTask;
    }

    private async Task DeleteAsync()
    {
        SessionCommandOutcome outcome;
        try
        {
            outcome = (await Context.Services.Sessions.DeleteAsync(SessionId, ScreenContext.NoCancel).ConfigureAwait(true)).Outcome;
        }
        catch (WorkoutStoreException)
        {
            outcome = SessionCommandOutcome.StoreFailed;
        }

        if (outcome == SessionCommandOutcome.Applied)
        {
            _ = await Context.Navigator.GoBackAsync().ConfigureAwait(true);
            return;
        }

        Status = Context.Formatter.Format(outcome == SessionCommandOutcome.StoreFailed ? TextKey.STATUS_SAVE_FAILED : TextKey.STATUS_NOT_APPLIED);
    }

    private void Show(WorkoutSession session, DisplayUnits units)
    {
        string date = SessionText.Date(Context, session);
        string start = Context.Formatter.TimeOfDay(SessionText.LocalStart(Context, session));
        _when = (date, start);
        TitleText = IsSummary ? Context.Formatter.Format(TextKey.SUMMARY_TITLE) : date;
        DurationText = Context.Formatter.Duration(session.GetActiveDuration(DateTimeOffset.MaxValue));
        SizeText = SessionText.Size(Context, session);
        NotesText = session.Notes ?? string.Empty;
        HasNotes = session.Notes is not null;
        Overview.Clear();
        Overview.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_DATE), date));
        Overview.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_START), start));
        Overview.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_END), SessionText.EndTime(Context, session)));
        Overview.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_PAUSED), Context.Formatter.Duration(session.GetPausedDuration(DateTimeOffset.MaxValue))));
        Activities.Clear();
        foreach (SessionActivity activity in session.Activities)
        {
            Activities.Add(activity.IsCardio ? CardioActivity(session, activity, units.Distance) : StrengthActivity(activity, units.Weight));
        }
    }

    private DetailActivity StrengthActivity(SessionActivity activity, WeightUnit unit)
    {
        List<DetailLine> lines = [.. activity.Sets.Select((set, index) => new DetailLine(
            SessionText.SetNumber(Context, set, index + 1),
            Context.Formatter.SetValues(set.Measurement, unit)))];
        return new DetailActivity(Context.Formatter.ExerciseName(activity) ?? string.Empty, lines);
    }

    private DetailActivity CardioActivity(WorkoutSession session, SessionActivity activity, DistanceUnit unit)
    {
        CardioEntry cardio = activity.Cardio!;
        string absent = Context.Formatter.Format(TextKey.VALUE_ABSENT);
        TimeSpan? time = session.GetCardioElapsed(activity.Id, DateTimeOffset.MaxValue);
        List<DetailLine> lines =
        [
            new(Context.Formatter.Format(TextKey.DETAIL_TIME), time is { } value ? Context.Formatter.Duration(value) : absent),
            new(Context.Formatter.Format(TextKey.DETAIL_DISTANCE), Context.Formatter.Distance(cardio.Distance, unit)),
            new(Context.Formatter.Format(TextKey.DETAIL_RESISTANCE), cardio.Resistance is { } resistance ? Context.Formatter.Count(resistance.Level) : absent),
            new(Context.Formatter.Format(TextKey.DETAIL_TYPED_AVERAGE_HEART_RATE), TypedBeatsText(cardio.AverageHeartRate, absent)),
            new(Context.Formatter.Format(TextKey.DETAIL_TYPED_PEAK_HEART_RATE), TypedBeatsText(cardio.PeakHeartRate, absent)),
        ];
        return new DetailActivity(CardioNames.Of(Context.Formatter, cardio.Type), lines);
    }

    private string TypedBeatsText(HeartRateBpm? heartRate, string absent)
    {
        return heartRate is { } value ? Context.Formatter.Format(TextKey.HEART_RATE_BPM, Context.Formatter.Count(value.BeatsPerMinute)) : absent;
    }
}
