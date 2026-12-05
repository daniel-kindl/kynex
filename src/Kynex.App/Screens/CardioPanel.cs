using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The current cardio block: its state, its times from the session times, its typed values in the display unit and its
/// heart rate. A value that the user did not record shows as absent, never as 0. The workout shows the live heart rate
/// in its own panel.
/// </summary>
/// <param name="formatter">The value formatter.</param>
internal sealed class CardioPanel(ValueFormatter formatter) : ObservableObject
{
    private Guid? _activityId;
    private DistanceUnit _unit = DistanceUnit.Kilometres;

    /// <summary>Gets a value indicating whether the block did not start yet.</summary>
    public bool IsNotStarted
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether the block runs.</summary>
    public bool IsRunning
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether the block stopped.</summary>
    public bool IsStopped
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the state of the block as text.</summary>
    public string StateText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the time from the start of the block, or the absent text before it starts.</summary>
    public string ElapsedText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the active time of the block: the elapsed time without the paused time.</summary>
    public string ActiveText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the stored distance with its unit, or the absent text.</summary>
    public string DistanceShown
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the stored resistance level, or the absent text.</summary>
    public string ResistanceShown
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the label of the distance input with its unit.</summary>
    public string DistanceLabel => formatter.Format(TextKey.LABEL_DISTANCE, formatter.Format(_unit == DistanceUnit.Miles ? TextKey.UNIT_MILES : TextKey.UNIT_KILOMETRES));

    /// <summary>Gets or sets the typed distance in the display unit. Empty is absent.</summary>
    public string DistanceText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed resistance level. Empty is absent.</summary>
    public string ResistanceText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the state text of a cardio block, for the activity list.</summary>
    /// <param name="formatter">The value formatter.</param>
    /// <param name="activity">The cardio activity.</param>
    /// <returns>Not started, running or stopped.</returns>
    public static string StateOf(ValueFormatter formatter, SessionActivity activity)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        ArgumentNullException.ThrowIfNull(activity);
        return formatter.Format(activity.CardioPeriod switch
        {
            null => TextKey.CARDIO_NOT_STARTED,
            { End: null } => TextKey.CARDIO_RUNNING_STATE,
            _ => TextKey.CARDIO_STOPPED,
        });
    }

    /// <summary>Shows a cardio block from the session, or nothing when the current activity is not cardio.</summary>
    /// <param name="session">The session.</param>
    /// <param name="activity">The current activity, or null.</param>
    /// <param name="unit">The distance display unit.</param>
    /// <param name="fillInputs">True to fill the inputs from the stored values.</param>
    public void Show(WorkoutSession session, SessionActivity? activity, DistanceUnit unit, bool fillInputs)
    {
        ArgumentNullException.ThrowIfNull(session);
        _unit = unit;
        OnPropertyChanged(nameof(DistanceLabel));
        if (activity is not { IsCardio: true } cardio)
        {
            _activityId = null;
            return;
        }

        _activityId = cardio.Id;
        IsNotStarted = cardio.CardioPeriod is null;
        IsRunning = cardio.CardioPeriod is { End: null };
        IsStopped = cardio.CardioPeriod is { End: not null };
        StateText = StateOf(formatter, cardio);
        DistanceShown = formatter.Distance(cardio.Cardio.Distance, unit);
        ResistanceShown = cardio.Cardio.Resistance is { } resistance ? formatter.Count(resistance.Level) : formatter.Format(TextKey.VALUE_ABSENT);
        if (fillInputs)
        {
            DistanceText = cardio.Cardio.Distance is { } distance ? formatter.DistanceNumber(distance, unit) : string.Empty;
            ResistanceText = cardio.Cardio.Resistance is { } level ? level.Level.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
        }
    }

    /// <summary>Updates the times from the session times.</summary>
    /// <param name="session">The session.</param>
    /// <param name="now">The instant now.</param>
    public void Tick(WorkoutSession session, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (_activityId is not { } activityId)
        {
            return;
        }

        ElapsedText = TimeText(session.GetCardioElapsed(activityId, now));
        ActiveText = TimeText(session.GetCardioActiveDuration(activityId, now));
    }

    /// <summary>Reads the typed values. An empty input is absent.</summary>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance, or null when absent.</param>
    /// <returns>True when each input is empty or valid.</returns>
    public bool TryRead(out Distance? distance, out Resistance? resistance)
    {
        distance = null;
        resistance = null;
        bool distanceValid = string.IsNullOrWhiteSpace(DistanceText) || formatter.TryParseDistance(DistanceText, _unit, out distance);
        bool resistanceValid = string.IsNullOrWhiteSpace(ResistanceText) || TryParseResistance(ResistanceText, out resistance);
        return distanceValid && resistanceValid;
    }

    /// <summary>Creates the command that saves the typed values of a cardio block.</summary>
    /// <param name="sessions">The session commands.</param>
    /// <param name="sessionId">The session.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <returns>The save, or null when an input is not valid.</returns>
    public Func<Task<SessionCommandResult>>? CreateSave(WorkoutSessionCommands sessions, Guid sessionId, Guid activityId)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        return TryRead(out Distance? distance, out Resistance? resistance)
            ? () => sessions.RecordCardioAsync(sessionId, activityId, distance, resistance, System.Threading.CancellationToken.None)
            : null;
    }

    private bool TryParseResistance(string text, [NotNullWhen(true)] out Resistance? resistance)
    {
        resistance = null;
        return formatter.TryParseCount(text, out int level) && Resistance.TryFromLevel(level, out resistance);
    }

    private string TimeText(TimeSpan? time)
    {
        return time is { } value ? formatter.Duration(value) : formatter.Format(TextKey.VALUE_ABSENT);
    }
}
