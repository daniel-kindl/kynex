using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>R5 (unit): a changed weight or changed repetitions carry to the later planned sets of the same value.</summary>
public sealed class SetCarryForwardTests
{
    [Fact]
    public void AUniformPlanCarriesTheChangedWeightToEveryLaterSet()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(100, 5), Lift(100, 5)];

        SetMeasurement[] carried = [.. SetCarryForward.Apply(targets, 0, Lift(102.5m, 5))];

        Assert.Equal([Lift(100, 5), Lift(102.5m, 5), Lift(102.5m, 5)], carried);
    }

    [Fact]
    public void APyramidKeepsItsSteps()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(110, 5), Lift(120, 5)];

        SetMeasurement[] carried = [.. SetCarryForward.Apply(targets, 0, Lift(102.5m, 5))];

        Assert.Equal([Lift(100, 5), Lift(110, 5), Lift(120, 5)], carried);
    }

    [Fact]
    public void ThePyramidStillCarriesTheRepsThatAreTheSameInEveryTarget()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(110, 5), Lift(120, 5)];

        SetMeasurement[] carried = [.. SetCarryForward.Apply(targets, 0, Lift(100, 8))];

        Assert.Equal([Lift(100, 5), Lift(110, 8), Lift(120, 8)], carried);
    }

    [Fact]
    public void ChangedRepsCarryAndTheUnchangedWeightStays()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(100, 5), Lift(100, 5)];

        SetMeasurement[] carried = [.. SetCarryForward.Apply(targets, 1, Lift(100, 8))];

        Assert.Equal([Lift(100, 5), Lift(100, 5)], carried.Take(2));
        Assert.Equal(Lift(100, 8), carried[2]);
    }

    [Fact]
    public void ANegativePositionLeavesTheTargetsUnchanged()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(100, 5)];

        SetMeasurement[] carried = [.. SetCarryForward.Apply(targets, -1, Lift(102.5m, 8))];

        Assert.Equal(targets, carried);
    }

    [Fact]
    public void ARevertedValueCarriesTheTargetAgain()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(100, 5), Lift(100, 5)];

        SetMeasurement[] carried = [.. SetCarryForward.Apply(targets, 0, Lift(100, 5))];

        Assert.Equal(targets, carried);
    }

    [Fact]
    public void ASetBeyondTheTargetsCarriesNothing()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(100, 5)];

        Assert.Equal(targets, SetCarryForward.Apply(targets, 2, Lift(110, 5)));
        Assert.Equal(targets, SetCarryForward.Apply(targets, 5, Lift(110, 5)));
    }

    [Fact]
    public void NoTargetsGiveNoValues()
    {
        Assert.Empty(SetCarryForward.Apply([], 0, Lift(100, 5)));
    }

    [Fact]
    public void AReferenceOfAnotherFormCarriesNothing()
    {
        SetMeasurement[] targets = [Lift(100, 5), Lift(100, 5)];
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.Reps, weight: null, RepetitionsOf(8), duration: null, out SetMeasurement? reps));

        Assert.Equal(targets, SetCarryForward.Apply(targets, 0, reps));
    }

    [Fact]
    public void ADurationCarriesLikeAnyOtherField()
    {
        Assert.True(Duration.TryFromSeconds(30, out Duration? thirty));
        Assert.True(Duration.TryFromSeconds(45, out Duration? fortyFive));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.Duration, weight: null, repetitions: null, thirty, out SetMeasurement? target));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.Duration, weight: null, repetitions: null, fortyFive, out SetMeasurement? changed));

        SetMeasurement[] carried = [.. SetCarryForward.Apply([target, target], 0, changed)];

        Assert.Equal([target, changed], carried);
    }

    [Fact]
    public void TheLastWorkingSetIsTheReferenceAndAWarmUpIsNever()
    {
        WorkingSet[] sets = [Done(Lift(60, 10), isWarmup: true), Done(Lift(102.5m, 5)), Done(Lift(40, 10), isWarmup: true)];

        Assert.Equal(1, SetCarryForward.ReferenceIndex(sets));
        Assert.Null(SetCarryForward.ReferenceIndex([Done(Lift(60, 10), isWarmup: true)]));
        Assert.Null(SetCarryForward.ReferenceIndex([]));
    }

    private static SetMeasurement Lift(decimal kilograms, int count)
    {
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, WeightOf(kilograms), RepetitionsOf(count), duration: null, out SetMeasurement? measurement));
        return measurement;
    }

    private static WorkingSet Done(SetMeasurement measurement, bool isWarmup = false)
    {
        return new WorkingSet(System.Guid.NewGuid(), measurement, System.DateTimeOffset.UnixEpoch) { IsWarmup = isWarmup };
    }

    private static Weight WeightOf(decimal kilograms)
    {
        Assert.True(Weight.TryFromKilograms(kilograms, out Weight? weight));
        return weight;
    }

    private static Repetitions RepetitionsOf(int count)
    {
        Assert.True(Repetitions.TryFromCount(count, out Repetitions? repetitions));
        return repetitions;
    }
}
