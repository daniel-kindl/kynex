using Kynex.Core.Training;
using Xunit;

namespace Kynex.Infrastructure.Tests;

/// <summary>Creates valid measurements for tests.</summary>
internal static class Measurements
{
    public static SetMeasurement Lift(decimal kilograms, int repetitions)
    {
        Assert.True(Weight.TryFromKilograms(kilograms, out Weight? weight));
        Assert.True(Repetitions.TryFromCount(repetitions, out Repetitions? count));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, count, duration: null, out SetMeasurement? measurement));
        return measurement;
    }

    public static SetMeasurement Hold(int seconds)
    {
        return Of(MeasurementForm.Duration, kilograms: null, repetitions: null, seconds);
    }

    public static SetMeasurement Of(MeasurementForm form, decimal? kilograms, int? repetitions, int? seconds)
    {
        Weight? weight = null;
        Repetitions? count = null;
        Duration? duration = null;
        if (kilograms is { } kg)
        {
            Assert.True(Weight.TryFromKilograms(kg, out weight));
        }

        if (repetitions is { } reps)
        {
            Assert.True(Repetitions.TryFromCount(reps, out count));
        }

        if (seconds is { } s)
        {
            Assert.True(Duration.TryFromSeconds(s, out duration));
        }

        Assert.True(SetMeasurement.TryCreate(form, weight, count, duration, out SetMeasurement? measurement));
        return measurement;
    }
}
