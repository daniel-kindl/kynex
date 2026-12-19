using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The inputs of a strength set: the typed values in the display unit, their steppers and their labels. The form of
/// the current exercise sets which inputs show (each stepper is a 48 x 48 dp target).
/// </summary>
internal sealed class SetEntry : ObservableObject
{
    private delegate bool TryParse(string? typed, out decimal value);

    private static readonly TimeSpan s_durationStep = TimeSpan.FromSeconds(5);
    private readonly ValueFormatter _formatter;
    private readonly Action? _onValuesChanged;
    private bool _hasOffer;
    private bool _isOffering;
    private string _offeredWeight = string.Empty;
    private string _offeredReps = string.Empty;
    private string _offeredDuration = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="SetEntry"/> class.</summary>
    /// <param name="formatter">The value formatter.</param>
    /// <param name="onValuesChanged">What to do when the user or an offer changes a typed value, or null.</param>
    public SetEntry(ValueFormatter formatter, Action? onValuesChanged = null)
    {
        _formatter = formatter;
        _onValuesChanged = onValuesChanged;
        IncreaseWeightCommand = new RelayCommand(() => StepWeight(+1));
        DecreaseWeightCommand = new RelayCommand(() => StepWeight(-1));
        IncreaseRepsCommand = new RelayCommand(() => RepsText = StepCount(RepsText, +1));
        DecreaseRepsCommand = new RelayCommand(() => RepsText = StepCount(RepsText, -1));
        IncreaseDurationCommand = new RelayCommand(() => StepDuration(+1));
        DecreaseDurationCommand = new RelayCommand(() => StepDuration(-1));
    }

    /// <summary>Gets the measurement form of the current exercise, or null when no strength exercise is current.</summary>
    public MeasurementForm? Form
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowWeight));
                OnPropertyChanged(nameof(ShowReps));
                OnPropertyChanged(nameof(ShowDuration));
                OnPropertyChanged(nameof(ShowDurationInput));
                OnPropertyChanged(nameof(WeightLabel));
                OnPropertyChanged(nameof(WeightShortLabel));
                OnPropertyChanged(nameof(WeightUnitLine));
            }
        }
    }

    /// <summary>Gets the weight unit of the inputs.</summary>
    public WeightUnit Unit
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(WeightLabel));
                OnPropertyChanged(nameof(WeightShortLabel));
                OnPropertyChanged(nameof(WeightUnitLine));
            }
        }
    }

    /// <summary>Gets a value indicating whether the current exercise records a weight.</summary>
    public bool ShowWeight => Form is MeasurementForm.WeightAndReps or MeasurementForm.AssistedReps or MeasurementForm.WeightAndDuration or MeasurementForm.Bodyweight;

    /// <summary>Gets a value indicating whether the current exercise records repetitions.</summary>
    public bool ShowReps => Form is MeasurementForm.WeightAndReps or MeasurementForm.AssistedReps or MeasurementForm.Reps or MeasurementForm.Bodyweight;

    /// <summary>Gets a value indicating whether the current exercise records a duration.</summary>
    public bool ShowDuration => Form is MeasurementForm.Duration or MeasurementForm.WeightAndDuration;

    /// <summary>Gets a value indicating whether the duration stepper shows: a ring takes its place while a timer runs.</summary>
    public bool ShowDurationInput => ShowDuration && !IsTimerShown;

    /// <summary>Gets or sets a value indicating whether the ring of a timed set replaces the duration stepper.</summary>
    public bool IsTimerShown
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowDurationInput));
            }
        }
    }

    /// <summary>Gets the label of the weight input with its unit: weight, assistance or added load.</summary>
    public string WeightLabel
    {
        get
        {
            string unit = _formatter.Format(Unit == WeightUnit.Pounds ? TextKey.UNIT_POUNDS : TextKey.UNIT_KILOGRAMS);
            string key = Form switch
            {
                MeasurementForm.AssistedReps => TextKey.LABEL_ASSISTANCE,
                MeasurementForm.Bodyweight => TextKey.LABEL_ADDED_LOAD,
                MeasurementForm.WeightAndReps or MeasurementForm.Reps or MeasurementForm.Duration or MeasurementForm.WeightAndDuration or null => TextKey.LABEL_WEIGHT,
                _ => TextKey.LABEL_WEIGHT,
            };
            return _formatter.Format(key, unit);
        }
    }

    /// <summary>Gets the short visible label of the weight input. <see cref="WeightLabel"/> stays its accessible name.</summary>
    public string WeightShortLabel => _formatter.Format(Form switch
    {
        MeasurementForm.AssistedReps => TextKey.LABEL_ASSISTANCE_SHORT,
        MeasurementForm.Bodyweight => TextKey.LABEL_ADDED_LOAD_SHORT,
        MeasurementForm.WeightAndReps or MeasurementForm.Reps or MeasurementForm.Duration or MeasurementForm.WeightAndDuration or null => TextKey.LABEL_WEIGHT_SHORT,
        _ => TextKey.LABEL_WEIGHT_SHORT,
    });

    /// <summary>Gets the unit line under the short weight label, such as "kg" or "kg, optional".</summary>
    public string WeightUnitLine
    {
        get
        {
            string unit = _formatter.Format(Unit == WeightUnit.Pounds ? TextKey.UNIT_POUNDS : TextKey.UNIT_KILOGRAMS);
            return Form == MeasurementForm.Bodyweight ? _formatter.Format(TextKey.LABEL_UNIT_OPTIONAL, unit) : unit;
        }
    }

    /// <summary>Gets or sets the typed weight in the display unit.</summary>
    public string WeightText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RaiseChange(nameof(WeightChanged), nameof(WeightChange));
                OnValuesChanged();
            }
        }
    } = string.Empty;

    /// <summary>Gets or sets the typed repetitions.</summary>
    public string RepsText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RaiseChange(nameof(RepsChanged), nameof(RepsChange));
                OnValuesChanged();
            }
        }
    } = string.Empty;

    /// <summary>Gets or sets the typed duration: seconds or m:ss.</summary>
    public string DurationText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RaiseChange(nameof(DurationChanged), nameof(DurationChange));
                OnValuesChanged();
            }
        }
    } = string.Empty;

    /// <summary>Gets a value indicating whether the typed weight differs from the weight that was offered. The input is outlined.</summary>
    public bool WeightChanged => Differs(WeightText, _offeredWeight, _hasOffer, _formatter.TryParseNumber);

    /// <summary>Gets a value indicating whether the typed repetitions differ from the offered ones.</summary>
    public bool RepsChanged => Differs(RepsText, _offeredReps, _hasOffer, TryParseReps);

    /// <summary>Gets a value indicating whether the typed duration differs from the offered one.</summary>
    public bool DurationChanged => Differs(DurationText, _offeredDuration, _hasOffer, TryParseSeconds);

    /// <summary>Gets the help text of the weight input when it changed, such as "Changed from 100 kg", else empty. It is the cue that is not a color.</summary>
    public string WeightChange => WeightChanged ? ChangedFrom(_offeredWeight.Length == 0 ? _offeredWeight : _offeredWeight + " " + _formatter.Format(Unit == WeightUnit.Pounds ? TextKey.UNIT_POUNDS : TextKey.UNIT_KILOGRAMS)) : string.Empty;

    /// <summary>Gets the help text of the repetitions input when it changed, such as "Changed from 5", else empty.</summary>
    public string RepsChange => RepsChanged ? ChangedFrom(_offeredReps) : string.Empty;

    /// <summary>Gets the help text of the duration input when it changed, such as "Changed from 0:30", else empty.</summary>
    public string DurationChange => DurationChanged ? ChangedFrom(_offeredDuration) : string.Empty;

    /// <summary>Gets or sets a value indicating whether the inputs are locked, because the store writes the set log.</summary>
    public bool IsLocked
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command that adds one weight step: 2.5 kg or 5 lb.</summary>
    public RelayCommand IncreaseWeightCommand { get; }

    /// <summary>Gets the command that takes away one weight step.</summary>
    public RelayCommand DecreaseWeightCommand { get; }

    /// <summary>Gets the command that adds one repetition.</summary>
    public RelayCommand IncreaseRepsCommand { get; }

    /// <summary>Gets the command that takes away one repetition.</summary>
    public RelayCommand DecreaseRepsCommand { get; }

    /// <summary>Gets the command that adds five seconds.</summary>
    public RelayCommand IncreaseDurationCommand { get; }

    /// <summary>Gets the command that takes away five seconds.</summary>
    public RelayCommand DecreaseDurationCommand { get; }

    /// <summary>Sets the exercise form and the unit of the inputs.</summary>
    /// <param name="form">The form, or null when no strength exercise is current.</param>
    /// <param name="unit">The weight unit.</param>
    public void Configure(MeasurementForm? form, WeightUnit unit)
    {
        Form = form;
        Unit = unit;
    }

    /// <summary>Fills the inputs from a set or a target. Null clears them.</summary>
    /// <param name="source">The values.</param>
    public void Fill(SetMeasurement? source)
    {
        WeightText = source?.Weight is { } weight ? _formatter.WeightNumber(weight, Unit) : string.Empty;
        RepsText = source?.Repetitions is { } reps ? reps.Count.ToString(CultureInfo.InvariantCulture) : string.Empty;
        DurationText = source?.Duration is { } duration ? _formatter.Duration(duration.ToTimeSpan()) : string.Empty;
    }

    /// <summary>
    /// Fills the inputs with the values that the set starts from, and keeps them. An input that the user changes from
    /// them is marked changed until the next offer. A start is never a recorded value.
    /// </summary>
    /// <param name="source">The values. Null clears the inputs and the marks.</param>
    public void Offer(SetMeasurement? source)
    {
        _hasOffer = source is not null;
        _offeredWeight = string.Empty;
        _offeredReps = string.Empty;
        _offeredDuration = string.Empty;
        _isOffering = true;
        Fill(source);
        _isOffering = false;
        _offeredWeight = WeightText;
        _offeredReps = RepsText;
        _offeredDuration = DurationText;
        RaiseChange(nameof(WeightChanged), nameof(WeightChange));
        RaiseChange(nameof(RepsChanged), nameof(RepsChange));
        RaiseChange(nameof(DurationChanged), nameof(DurationChange));
        _onValuesChanged?.Invoke();
    }

    /// <summary>Gets a value indicating whether the user left every input as offered. Without an offer, it means that no input has text.</summary>
    public bool IsUntouched => _hasOffer
        ? !(WeightChanged || RepsChanged || DurationChanged)
        : string.IsNullOrWhiteSpace(WeightText) && string.IsNullOrWhiteSpace(RepsText) && string.IsNullOrWhiteSpace(DurationText);

    /// <summary>Gets the targets of an activity with the carried values of this entry (R5).</summary>
    /// <param name="activity">The strength activity.</param>
    /// <param name="isWarmup">True when the entry is a warm-up. It is no reference.</param>
    /// <returns>The targets, as many as the activity has.</returns>
    public IReadOnlyList<SetMeasurement> CarriedTargets(SessionActivity activity, bool isWarmup)
    {
        return SetCarryForward.Targets(activity, isWarmup ? SetEdits.None : ReadEdits());
    }

    /// <summary>Reads each input on its own: the ones that the user changed from the offer and that hold a valid value.</summary>
    /// <returns>The changed fields. An unreadable field is not edited, so it does not hide the others.</returns>
    public SetEdits ReadEdits()
    {
        bool blankWeight = string.IsNullOrWhiteSpace(WeightText);
        Weight? weight = null;
        bool weightEdited = ShowWeight && WeightChanged
            && (blankWeight ? Form == MeasurementForm.Bodyweight : _formatter.TryParseWeight(WeightText, Unit, out weight));
        Repetitions? reps = null;
        bool repsEdited = ShowReps && RepsChanged && _formatter.TryParseCount(RepsText, out int count) && Repetitions.TryFromCount(count, out reps);
        Duration? duration = null;
        bool durationEdited = ShowDuration && DurationChanged && _formatter.TryParseDuration(DurationText, out TimeSpan time) && Duration.TryFromSeconds((int)time.TotalSeconds, out duration);
        return new SetEdits(weightEdited, weight, repsEdited, reps, durationEdited, duration);
    }

    /// <summary>Reads the typed values in the form of the current exercise.</summary>
    /// <param name="measurement">The values in the canonical units.</param>
    /// <returns>True when the typed values are a valid set.</returns>
    public bool TryRead([NotNullWhen(true)] out SetMeasurement? measurement)
    {
        return TryRead(measuredDuration: null, out measurement);
    }

    /// <summary>Reads the typed target time of a timed set.</summary>
    /// <param name="target">The target time.</param>
    /// <returns>True when the typed time is a valid duration.</returns>
    public bool TryReadTarget([NotNullWhen(true)] out Duration? target)
    {
        target = null;
        return ShowDuration && _formatter.TryParseDuration(DurationText, out TimeSpan time) && Duration.TryFromSeconds((int)time.TotalSeconds, out target);
    }

    /// <summary>Reads the typed values, with the time that a timer measured instead of the typed time.</summary>
    /// <param name="measuredDuration">The measured time, or null to read the typed time.</param>
    /// <param name="measurement">The values in the canonical units.</param>
    /// <returns>True when the values are a valid set.</returns>
    public bool TryRead(Duration? measuredDuration, [NotNullWhen(true)] out SetMeasurement? measurement)
    {
        measurement = null;
        if (Form is not { } form)
        {
            return false;
        }

        Weight? weight = null;
        Repetitions? reps = null;
        Duration? duration = measuredDuration;
        bool readWeight = form is MeasurementForm.WeightAndReps or MeasurementForm.AssistedReps or MeasurementForm.WeightAndDuration
            || (form is MeasurementForm.Bodyweight && !string.IsNullOrWhiteSpace(WeightText));
        bool weightValid = !readWeight || _formatter.TryParseWeight(WeightText, Unit, out weight);
        bool repsValid = !ShowReps || (_formatter.TryParseCount(RepsText, out int count) && Repetitions.TryFromCount(count, out reps));
        bool durationValid = !ShowDuration || measuredDuration is not null || TryReadTarget(out duration);
        return weightValid && repsValid && durationValid && SetMeasurement.TryCreate(form, weight, reps, duration, out measurement);
    }

    private bool TryParseReps(string? typed, out decimal value)
    {
        bool parsed = _formatter.TryParseCount(typed, out int count);
        value = count;
        return parsed;
    }

    private bool TryParseSeconds(string? typed, out decimal value)
    {
        bool parsed = _formatter.TryParseDuration(typed, out TimeSpan time);
        value = (decimal)time.TotalSeconds;
        return parsed;
    }

    /// <summary>Tells whether the typed text differs from the offered one. Numbers compare by value.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="offered">The offered text. It is empty for an optional field that the offer leaves out.</param>
    /// <param name="hasOffer">True when the set started from an offer. Without one nothing differs.</param>
    /// <param name="parse">The parser of the number or the duration.</param>
    /// <returns>True when the values differ.</returns>
    private static bool Differs(string typed, string offered, bool hasOffer, TryParse parse)
    {
        return hasOffer && (parse(typed, out decimal typedValue) && parse(offered, out decimal offeredValue)
            ? typedValue != offeredValue
            : !string.Equals(typed.Trim(), offered, StringComparison.Ordinal));
    }

    private string ChangedFrom(string offered)
    {
        return offered.Length == 0 ? _formatter.Format(TextKey.CHANGED_FROM_NONE) : _formatter.Format(TextKey.CHANGED_FROM, offered);
    }

    private void OnValuesChanged()
    {
        if (!_isOffering)
        {
            _onValuesChanged?.Invoke();
        }
    }

    private void RaiseChange(string changed, string change)
    {
        OnPropertyChanged(changed);
        OnPropertyChanged(change);
    }

    private string StepCount(string text, int direction)
    {
        int value = _formatter.TryParseCount(text, out int count) ? count : 0;
        return Math.Max(0, value + direction).ToString(CultureInfo.InvariantCulture);
    }

    private void StepWeight(int direction)
    {
        decimal step = Unit == WeightUnit.Pounds ? 5m : 2.5m;
        decimal value = _formatter.TryParseNumber(WeightText, out decimal typed) ? typed : 0m;
        WeightText = _formatter.Number(Math.Max(0m, value + (direction * step)));
    }

    private void StepDuration(int direction)
    {
        TimeSpan value = _formatter.TryParseDuration(DurationText, out TimeSpan typed) ? typed : TimeSpan.Zero;
        TimeSpan next = value + (direction * s_durationStep);
        DurationText = _formatter.Duration(next < TimeSpan.Zero ? TimeSpan.Zero : next);
    }
}
