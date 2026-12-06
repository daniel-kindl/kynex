using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The inputs of the cardio values of a correction (D9): the distance, the resistance, and the average and peak heart
/// rate. An empty input is absent. The cardio type and the cardio period do not change.
/// </summary>
/// <param name="formatter">The value formatter.</param>
internal sealed class CardioValuesEntry(ValueFormatter formatter) : ObservableObject
{
    private DistanceUnit _unit = DistanceUnit.Kilometres;

    /// <summary>Gets the label of the distance input with its unit.</summary>
    public string DistanceLabel => formatter.Format(TextKey.LABEL_DISTANCE, formatter.Format(_unit == DistanceUnit.Miles ? TextKey.UNIT_MILES : TextKey.UNIT_KILOMETRES));

    /// <summary>Gets or sets the typed distance in the display unit.</summary>
    public string DistanceText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed resistance level.</summary>
    public string ResistanceText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed average heart rate in beats per minute.</summary>
    public string AverageHeartRateText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed peak heart rate in beats per minute.</summary>
    public string PeakHeartRateText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Sets the distance unit of the inputs.</summary>
    /// <param name="unit">The distance display unit.</param>
    public void Configure(DistanceUnit unit)
    {
        _unit = unit;
        OnPropertyChanged(nameof(DistanceLabel));
    }

    /// <summary>Fills the inputs from the stored values.</summary>
    /// <param name="cardio">The stored values.</param>
    public void Fill(CardioEntry cardio)
    {
        ArgumentNullException.ThrowIfNull(cardio);
        DistanceText = cardio.Distance is { } distance ? formatter.DistanceNumber(distance, _unit) : string.Empty;
        ResistanceText = cardio.Resistance is { } level ? level.Level.ToString(CultureInfo.InvariantCulture) : string.Empty;
        AverageHeartRateText = cardio.AverageHeartRate is { } average ? average.BeatsPerMinute.ToString(CultureInfo.InvariantCulture) : string.Empty;
        PeakHeartRateText = cardio.PeakHeartRate is { } peak ? peak.BeatsPerMinute.ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    /// <summary>Creates the correction that saves the typed values of a cardio block.</summary>
    /// <param name="corrections">The correction commands.</param>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <returns>The correction, or null when an input is not valid.</returns>
    public Func<Task<SessionCommandResult>>? CreateSave(WorkoutCorrectionCommands corrections, Guid sessionId, Guid activityId)
    {
        ArgumentNullException.ThrowIfNull(corrections);
        Distance? distance = null;
        Resistance? resistance = null;
        HeartRateBpm? average = null;
        HeartRateBpm? peak = null;
        bool valid = (string.IsNullOrWhiteSpace(DistanceText) || formatter.TryParseDistance(DistanceText, _unit, out distance))
            && (string.IsNullOrWhiteSpace(ResistanceText) || TryParseResistance(ResistanceText, out resistance))
            && (string.IsNullOrWhiteSpace(AverageHeartRateText) || TryParseHeartRate(AverageHeartRateText, out average))
            && (string.IsNullOrWhiteSpace(PeakHeartRateText) || TryParseHeartRate(PeakHeartRateText, out peak));
        return valid
            ? () => corrections.RecordCardioAsync(sessionId, activityId, distance, resistance, average, peak, CancellationToken.None)
            : null;
    }

    private bool TryParseResistance(string text, [NotNullWhen(true)] out Resistance? resistance)
    {
        resistance = null;
        return formatter.TryParseCount(text, out int level) && Resistance.TryFromLevel(level, out resistance);
    }

    private bool TryParseHeartRate(string text, [NotNullWhen(true)] out HeartRateBpm? heartRate)
    {
        heartRate = null;
        return formatter.TryParseCount(text, out int beats) && HeartRateBpm.TryFromBeatsPerMinute(beats, out heartRate);
    }
}
