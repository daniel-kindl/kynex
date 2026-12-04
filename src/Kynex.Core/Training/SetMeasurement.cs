using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>The values of one set in its measurement form. The form sets which values are required and which are not allowed.</summary>
public sealed record SetMeasurement
{
    private SetMeasurement(MeasurementForm form, Weight? weight, Repetitions? repetitions, Duration? duration)
    {
        Form = form;
        Weight = weight;
        Repetitions = repetitions;
        Duration = duration;
    }

    /// <summary>Gets the measurement form.</summary>
    public MeasurementForm Form { get; }

    /// <summary>
    /// Gets the weight. It is the lifted load for <see cref="MeasurementForm.WeightAndReps"/> and
    /// <see cref="MeasurementForm.WeightAndDuration"/>, the assistance for <see cref="MeasurementForm.AssistedReps"/>,
    /// and the optional added load for <see cref="MeasurementForm.Bodyweight"/>. Other forms have no weight.
    /// </summary>
    public Weight? Weight { get; }

    /// <summary>Gets the number of repetitions, or null when the form has no repetitions.</summary>
    public Repetitions? Repetitions { get; }

    /// <summary>Gets the duration, or null when the form has no duration.</summary>
    public Duration? Duration { get; }

    /// <summary>
    /// Creates a measurement. Each form requires its values and allows no other value. A lifted load and an
    /// assistance must be more than 0 kg. The added load of a bodyweight set is optional and can be 0 kg.
    /// </summary>
    /// <param name="form">The measurement form.</param>
    /// <param name="weight">The weight, or null.</param>
    /// <param name="repetitions">The number of repetitions, or null.</param>
    /// <param name="duration">The duration, or null.</param>
    /// <param name="measurement">The measurement, or null when the values do not match the form.</param>
    /// <returns>True when the values match the form.</returns>
    public static bool TryCreate(
        MeasurementForm form,
        Weight? weight,
        Repetitions? repetitions,
        Duration? duration,
        [NotNullWhen(true)] out SetMeasurement? measurement)
    {
        bool valid = form switch
        {
            MeasurementForm.WeightAndReps or MeasurementForm.AssistedReps =>
                IsPositive(weight) && repetitions is not null && duration is null,
            MeasurementForm.Reps => weight is null && repetitions is not null && duration is null,
            MeasurementForm.Duration => weight is null && repetitions is null && duration is not null,
            MeasurementForm.WeightAndDuration => IsPositive(weight) && repetitions is null && duration is not null,
            MeasurementForm.Bodyweight => repetitions is not null && duration is null,
            _ => false,
        };
        measurement = valid ? new SetMeasurement(form, weight, repetitions, duration) : null;
        return valid;
    }

    internal static bool AllHaveForm(IEnumerable<SetMeasurement> measurements, MeasurementForm form)
    {
        return measurements.All(measurement => measurement.Form == form);
    }

    private static bool IsPositive([NotNullWhen(true)] Weight? weight)
    {
        return weight is { Kilograms: > 0m };
    }
}
