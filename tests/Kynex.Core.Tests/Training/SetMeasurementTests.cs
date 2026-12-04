using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class SetMeasurementTests
{
    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, 60, 8, null)]
    [InlineData(MeasurementForm.Reps, null, 20, null)]
    [InlineData(MeasurementForm.AssistedReps, 25, 8, null)]
    [InlineData(MeasurementForm.Duration, null, null, 60)]
    [InlineData(MeasurementForm.WeightAndDuration, 32, null, 45)]
    [InlineData(MeasurementForm.Bodyweight, 10, 6, null)]
    [InlineData(MeasurementForm.Bodyweight, null, 12, null)]
    public void EachFormAcceptsACompleteSet(MeasurementForm form, int? kilograms, int? repetitions, int? seconds)
    {
        Assert.True(SetMeasurement.TryCreate(
            form,
            WeightOf(kilograms),
            RepetitionsOf(repetitions),
            DurationOf(seconds),
            out SetMeasurement? measurement));

        Assert.Equal(form, measurement.Form);
        Assert.Equal(WeightOf(kilograms), measurement.Weight);
        Assert.Equal(RepetitionsOf(repetitions), measurement.Repetitions);
        Assert.Equal(DurationOf(seconds), measurement.Duration);
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, null, 8, null)]
    [InlineData(MeasurementForm.WeightAndReps, 60, null, null)]
    [InlineData(MeasurementForm.Reps, null, null, null)]
    [InlineData(MeasurementForm.AssistedReps, null, 8, null)]
    [InlineData(MeasurementForm.AssistedReps, 25, null, null)]
    [InlineData(MeasurementForm.Duration, null, null, null)]
    [InlineData(MeasurementForm.WeightAndDuration, null, null, 45)]
    [InlineData(MeasurementForm.WeightAndDuration, 32, null, null)]
    [InlineData(MeasurementForm.Bodyweight, 10, null, null)]
    public void EachFormRejectsAMissingRequiredValue(MeasurementForm form, int? kilograms, int? repetitions, int? seconds)
    {
        Assert.False(SetMeasurement.TryCreate(
            form,
            WeightOf(kilograms),
            RepetitionsOf(repetitions),
            DurationOf(seconds),
            out SetMeasurement? measurement));

        Assert.Null(measurement);
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, 60, 8, 30)]
    [InlineData(MeasurementForm.Reps, 20, 20, null)]
    [InlineData(MeasurementForm.Reps, null, 20, 30)]
    [InlineData(MeasurementForm.AssistedReps, 25, 8, 30)]
    [InlineData(MeasurementForm.Duration, 10, null, 60)]
    [InlineData(MeasurementForm.Duration, null, 5, 60)]
    [InlineData(MeasurementForm.WeightAndDuration, 32, 5, 45)]
    [InlineData(MeasurementForm.Bodyweight, null, 12, 30)]
    public void EachFormRejectsAValueThatItDoesNotAllow(MeasurementForm form, int? kilograms, int? repetitions, int? seconds)
    {
        Assert.False(SetMeasurement.TryCreate(
            form,
            WeightOf(kilograms),
            RepetitionsOf(repetitions),
            DurationOf(seconds),
            out SetMeasurement? measurement));

        Assert.Null(measurement);
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, 8, null)]
    [InlineData(MeasurementForm.AssistedReps, 8, null)]
    [InlineData(MeasurementForm.WeightAndDuration, null, 45)]
    public void AZeroWeightIsRejectedWhereTheFormNeedsAWeight(MeasurementForm form, int? repetitions, int? seconds)
    {
        Assert.False(SetMeasurement.TryCreate(
            form,
            WeightOf(0),
            RepetitionsOf(repetitions),
            DurationOf(seconds),
            out SetMeasurement? measurement));

        Assert.Null(measurement);
    }

    [Fact]
    public void ABodyweightSetAcceptsAnAddedLoadOfZeroKilograms()
    {
        Assert.True(SetMeasurement.TryCreate(
            MeasurementForm.Bodyweight,
            WeightOf(0),
            RepetitionsOf(10),
            duration: null,
            out SetMeasurement? measurement));

        Assert.Equal(WeightOf(0), measurement.Weight);
    }

    [Fact]
    public void AnUndefinedFormIsRejected()
    {
        Assert.False(SetMeasurement.TryCreate(
            (MeasurementForm)99,
            WeightOf(10),
            RepetitionsOf(10),
            DurationOf(10),
            out SetMeasurement? measurement));

        Assert.Null(measurement);
    }

    internal static Weight? WeightOf(int? kilograms)
    {
        return kilograms is { } value && Weight.TryFromKilograms(value, out Weight? weight) ? weight : null;
    }

    internal static Repetitions? RepetitionsOf(int? count)
    {
        return count is { } value && Repetitions.TryFromCount(value, out Repetitions? repetitions) ? repetitions : null;
    }

    internal static Duration? DurationOf(int? seconds)
    {
        return seconds is { } value && Duration.TryFromSeconds(value, out Duration? duration) ? duration : null;
    }
}
