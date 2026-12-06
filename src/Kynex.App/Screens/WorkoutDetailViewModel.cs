using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The read-only detail of a finished workout, or its summary right after Finish. Values show in the display unit. A
/// value that was not recorded shows as absent, and the heart rate shows no number without sensor data.
/// </summary>
internal sealed class WorkoutDetailViewModel : Screen
{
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

    /// <summary>Gets the activities in order.</summary>
    public ObservableCollection<DetailActivity> Activities { get; } = [];

    /// <summary>Gets the command that goes Home after the summary.</summary>
    public AsyncCommand DoneCommand { get; }

    /// <summary>Gets the command that goes back to History.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that opens the correction of the workout.</summary>
    public AsyncCommand EditCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        WorkoutSession? session;
        DisplayUnits units;
        try
        {
            units = await Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            session = await Context.Services.Sessions.FindAsync(SessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        if (session is null)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Show(session, units);
    }

    private void Show(WorkoutSession session, DisplayUnits units)
    {
        string date = SessionText.Date(Context, session);
        TitleText = IsSummary ? Context.Formatter.Format(TextKey.SUMMARY_TITLE) : date;
        DurationText = Context.Formatter.Duration(session.GetActiveDuration(DateTimeOffset.MaxValue));
        SizeText = SessionText.Size(Context, session);
        NotesText = session.Notes ?? string.Empty;
        HasNotes = session.Notes is not null;
        Overview.Clear();
        Overview.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_DATE), date));
        Overview.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_START), Context.Formatter.TimeOfDay(SessionText.LocalStart(Context, session))));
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
            Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count(index + 1)),
            Context.Formatter.SetValues(set.Measurement, unit)))];
        return new DetailActivity(activity.ExerciseName ?? string.Empty, lines);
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
            new(Context.Formatter.Format(TextKey.DETAIL_HEART_RATE), HeartRate(cardio.AverageHeartRate)),
            new(Context.Formatter.Format(TextKey.DETAIL_PEAK_HEART_RATE), HeartRate(cardio.PeakHeartRate)),
        ];
        return new DetailActivity(CardioNames.Of(Context.Formatter, cardio.Type), lines);
    }

    private string HeartRate(HeartRateBpm? heartRate)
    {
        return heartRate is { } value
            ? Context.Formatter.Format(TextKey.HEART_RATE_BPM, Context.Formatter.Count(value.BeatsPerMinute))
            : Context.Formatter.Format(TextKey.HEART_RATE_UNAVAILABLE);
    }
}
