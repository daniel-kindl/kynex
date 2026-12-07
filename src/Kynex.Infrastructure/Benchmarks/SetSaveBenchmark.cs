using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Benchmarks;

/// <summary>
/// The PERF-001 set save (AC-039). Each trial changes a working set with the command that the active workout uses, and
/// stops the time when the store acknowledges the durable commit. The benchmark starts its own workout and discards it
/// at the end.
/// </summary>
public static class SetSaveBenchmark
{
    /// <summary>Runs the trials.</summary>
    /// <param name="commands">The workout commands of the app.</param>
    /// <param name="trials">The number of trials.</param>
    /// <param name="cancellationToken">Stops the benchmark between two trials.</param>
    /// <returns>The time of each trial, or null for a trial that the store did not acknowledge.</returns>
    /// <exception cref="InvalidOperationException">A workout is already open. The benchmark changes nothing.</exception>
    public static async Task<IReadOnlyList<TimeSpan?>> RunAsync(WorkoutSessionCommands commands, int trials, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentOutOfRangeException.ThrowIfNegative(trials);
        SessionCommandResult start = await commands.StartAsync(cancellationToken).ConfigureAwait(false);
        if (start.Outcome != SessionCommandOutcome.Applied || start.Session is null)
        {
            throw new InvalidOperationException("A workout is open. Finish it before the set save benchmark.");
        }

        Guid sessionId = start.Session.Id;
        try
        {
            Guid activityId = Guid.NewGuid();
            Guid setId = Guid.NewGuid();
            Require(await commands.AddActivityAsync(sessionId, activityId, BuiltInExercises.All[0].Id, cancellationToken).ConfigureAwait(false));
            Require(await commands.RecordSetAsync(sessionId, activityId, setId, Measurement(-1), cancellationToken).ConfigureAwait(false));
            List<TimeSpan?> samples = [with(trials)];
            for (int trial = 0; trial < trials; trial++)
            {
                long begin = Stopwatch.GetTimestamp();
                SessionCommandResult result = await commands.CorrectSetAsync(sessionId, setId, Measurement(trial), cancellationToken).ConfigureAwait(false);
                TimeSpan elapsed = Stopwatch.GetElapsedTime(begin);
                samples.Add(result.Outcome == SessionCommandOutcome.Applied ? elapsed : null);
            }

            return samples;
        }
        finally
        {
            _ = await commands.DiscardAsync(sessionId, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Gives the values of a trial. Two trials in a row never have the same values, so each trial is a change.</summary>
    /// <param name="trial">The trial, or -1 for the first record.</param>
    /// <returns>The values.</returns>
    /// <exception cref="InvalidOperationException">The values are not a valid set. The fixed values never cause it.</exception>
    internal static SetMeasurement Measurement(int trial)
    {
        int step = trial + 1;
        return Weight.TryFromKilograms(60m + (step % 2 * 2.5m), out Weight? weight)
            && Repetitions.TryFromCount(5 + (step % 3), out Repetitions? count)
            && SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, count, duration: null, out SetMeasurement? measurement)
            ? measurement
            : throw new InvalidOperationException("The set save benchmark made a set that is not valid.");
    }

    private static void Require(SessionCommandResult result)
    {
        if (result.Outcome != SessionCommandOutcome.Applied)
        {
            throw new InvalidOperationException("The set save benchmark could not prepare its workout.");
        }
    }
}
