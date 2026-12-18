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
    private string _storedDistance = string.Empty;
    private string _storedResistance = string.Empty;
    private Distance? _storedDistanceValue;
    private Resistance? _storedResistanceValue;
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
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsValuesExpanded));
                OnPropertyChanged(nameof(ShowsValuesToggle));
            }
        }
    }

    /// <summary>Gets a value indicating whether the user opened the collapsed values. A new activity closes them.</summary>
    public bool IsValuesOpen
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsValuesExpanded));
                OnPropertyChanged(nameof(ValuesToggleName));
            }
        }
    }

    /// <summary>Gets a value indicating whether the inputs of the values show: after Stop, or when the user opened them.</summary>
    public bool IsValuesExpanded => IsStopped || IsValuesOpen;

    /// <summary>Gets a value indicating whether the row that opens and closes the values shows. After Stop, the values are open and have no row.</summary>
    public bool ShowsValuesToggle => !IsStopped;

    /// <summary>Gets the accessible name of the row of the values, with its state: collapsed or expanded.</summary>
    public string ValuesToggleName => formatter.Format(IsValuesOpen ? TextKey.CARDIO_VALUES_EXPANDED : TextKey.CARDIO_VALUES_COLLAPSED);

    /// <summary>Gets the line under the row of the values: what is recorded, or that nothing is.</summary>
    public string ValuesSummary
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the typed values differ from the stored ones, so leaving the block would lose them.</summary>
    public bool HasPendingValues => _activityId is not null
        && (!string.Equals(DistanceText.Trim(), _storedDistance, StringComparison.Ordinal) || !string.Equals(ResistanceText.Trim(), _storedResistance, StringComparison.Ordinal));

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

    /// <summary>Tells whether an activity is a cardio block that stopped.</summary>
    /// <param name="activity">The activity.</param>
    /// <returns>True for a stopped cardio block.</returns>
    public static bool IsDone(SessionActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.CardioPeriod is { End: not null };
    }

    /// <summary>Gets the name of a cardio type, such as "Running".</summary>
    /// <param name="formatter">The value formatter.</param>
    /// <param name="type">The cardio type.</param>
    /// <returns>The name.</returns>
    public static string NameOf(ValueFormatter formatter, CardioType type)
    {
        return CardioNames.Of(formatter, type);
    }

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
            // Without a cardio block, no state shows, so the buttons of an earlier block never stay.
            _activityId = null;
            IsNotStarted = false;
            IsRunning = false;
            IsStopped = false;
            IsValuesOpen = false;
            return;
        }

        // A reload of the same block, such as Pause or Resume, keeps what the user typed and did not save.
        bool keepTyped = _activityId == cardio.Id && HasPendingValues;
        if (_activityId != cardio.Id)
        {
            IsValuesOpen = false;
        }

        _activityId = cardio.Id;
        IsNotStarted = cardio.CardioPeriod is null;
        IsRunning = cardio.CardioPeriod is { End: null };
        IsStopped = cardio.CardioPeriod is { End: not null };
        StateText = StateOf(formatter, cardio);
        ShowStored(cardio.Cardio.Distance, cardio.Cardio.Resistance, unit);
        _storedDistanceValue = cardio.Cardio.Distance;
        _storedResistanceValue = cardio.Cardio.Resistance;
        _storedDistance = cardio.Cardio.Distance is { } stored ? formatter.DistanceNumber(stored, unit) : string.Empty;
        _storedResistance = cardio.Cardio.Resistance is { } storedLevel ? storedLevel.Level.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
        if (fillInputs && !keepTyped)
        {
            FillFromStored();
        }
    }

    /// <summary>
    /// Takes the values that the store just wrote as the stored baseline, with the text that shows them. The write succeeded, so
    /// the store holds them, also when the read that follows fails.
    /// </summary>
    /// <param name="distance">The distance that was written, or null when absent.</param>
    /// <param name="resistance">The resistance that was written, or null when absent.</param>
    private void MarkSaved(Distance? distance, Resistance? resistance)
    {
        _storedDistanceValue = distance;
        _storedResistanceValue = resistance;
        _storedDistance = distance is null ? string.Empty : formatter.DistanceNumber(distance, _unit);
        _storedResistance = resistance is null ? string.Empty : resistance.Level.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ShowStored(distance, resistance, _unit);
    }

    /// <summary>Shows the stored values in the read-only texts and the collapsed summary.</summary>
    /// <param name="distance">The stored distance, or null when absent.</param>
    /// <param name="resistance">The stored resistance, or null when absent.</param>
    /// <param name="unit">The distance unit to show.</param>
    private void ShowStored(Distance? distance, Resistance? resistance, DistanceUnit unit)
    {
        DistanceShown = formatter.Distance(distance, unit);
        ResistanceShown = resistance is { } level ? formatter.Count(level.Level) : formatter.Format(TextKey.VALUE_ABSENT);
        ValuesSummary = distance is not null || resistance is not null
            ? formatter.Format(TextKey.CARDIO_VALUES_SUMMARY, DistanceShown, ResistanceShown)
            : formatter.Format(TextKey.CARDIO_VALUES_NONE);
    }

    /// <summary>Shows the stored values in the inputs, as the store formats them. Typed text is replaced.</summary>
    public void FillFromStored()
    {
        DistanceText = _storedDistance;
        ResistanceText = _storedResistance;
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

        // An input that still shows what the store gave keeps the stored value. The text is rounded, so reading it back would change the value.
        bool distanceValid = true;
        if (_activityId is not null && string.Equals(DistanceText.Trim(), _storedDistance, StringComparison.Ordinal))
        {
            distance = _storedDistanceValue;
        }
        else
        {
            distanceValid = string.IsNullOrWhiteSpace(DistanceText) || formatter.TryParseDistance(DistanceText, _unit, out distance);
        }

        bool resistanceValid = true;
        if (_activityId is not null && string.Equals(ResistanceText.Trim(), _storedResistance, StringComparison.Ordinal))
        {
            resistance = _storedResistanceValue;
        }
        else
        {
            resistanceValid = string.IsNullOrWhiteSpace(ResistanceText) || TryParseResistance(ResistanceText, out resistance);
        }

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
            ? async () =>
            {
                SessionCommandResult result = await sessions.RecordCardioAsync(sessionId, activityId, distance, resistance, System.Threading.CancellationToken.None).ConfigureAwait(true);
                if (result.Outcome == SessionCommandOutcome.Applied)
                {
                    // The store holds what was written, whatever the read after it gives.
                    MarkSaved(distance, resistance);
                }

                return result;
            }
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
