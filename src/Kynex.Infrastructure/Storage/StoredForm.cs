using System;
using System.IO;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Storage;

/// <summary>Maps a measurement form to its stored text and back. The text values are part of the schema.</summary>
internal static class StoredForm
{
    public static string ToText(MeasurementForm form)
    {
        return form switch
        {
            MeasurementForm.WeightAndReps => "weight-and-reps",
            MeasurementForm.Reps => "reps",
            MeasurementForm.AssistedReps => "assisted-reps",
            MeasurementForm.Duration => "duration",
            MeasurementForm.WeightAndDuration => "weight-and-duration",
            MeasurementForm.Bodyweight => "bodyweight",
            _ => throw new ArgumentOutOfRangeException(nameof(form), form, message: null),
        };
    }

    public static MeasurementForm ToForm(string text)
    {
        return text switch
        {
            "weight-and-reps" => MeasurementForm.WeightAndReps,
            "reps" => MeasurementForm.Reps,
            "assisted-reps" => MeasurementForm.AssistedReps,
            "duration" => MeasurementForm.Duration,
            "weight-and-duration" => MeasurementForm.WeightAndDuration,
            "bodyweight" => MeasurementForm.Bodyweight,
            _ => throw new InvalidDataException("The store has a measurement form that this build does not know."),
        };
    }
}
