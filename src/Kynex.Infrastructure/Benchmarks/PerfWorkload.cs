using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Benchmarks;

/// <summary>
/// The PERF-001 data set (AC-039): 1,000 completed strength workouts with 20 working sets and 250 heart rate samples
/// each. Each value comes from the number of the workout and the seed date, so two runs on the same date write the same
/// data. The newest workout is on the day before the seed date, one workout each day, so each period of Progress has
/// workouts. The data is synthetic.
/// </summary>
public static class PerfWorkload
{
    private const int ACTIVITIES = 4;
    private const int BATCH = 25;
    private const short SESSION_KIND = 1;
    private const short ACTIVITY_KIND = 2;
    private const short SET_KIND = 3;

    private static readonly TimeOnly s_startTime = new(17, 0);
    private static readonly TimeSpan s_length = TimeSpan.FromHours(1);
    private static readonly TimeSpan s_sampleStep = TimeSpan.FromSeconds(14);
    private static readonly HeartRateSensor s_sensor = new("02:00:00:00:00:01", "PERF-001 sensor");
    private static readonly ExerciseDefinition[] s_lifts = [.. BuiltInExercises.All.Where(static exercise => exercise.Form == MeasurementForm.WeightAndReps)];

    /// <summary>Gets the number of workouts in the data set.</summary>
    public static int SessionCount => 1000;

    /// <summary>Gets the number of working sets in each workout.</summary>
    public static int SetsPerSession => 20;

    /// <summary>Gets the number of heart rate samples in each workout.</summary>
    public static int SamplesPerSession => 250;

    /// <summary>Gets the identifier of one workout of the data set. It does not depend on the seed date.</summary>
    /// <param name="number">The number of the workout, from 0.</param>
    /// <returns>The identifier.</returns>
    public static Guid SessionId(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        return Fixed(number, SESSION_KIND, 0);
    }

    /// <summary>Builds one completed workout of the data set.</summary>
    /// <param name="number">The number of the workout, from 0.</param>
    /// <param name="seedDate">The UTC date of the seed. The newest workout starts on the day before it.</param>
    /// <returns>The workout.</returns>
    public static WorkoutSession Session(int number, DateOnly seedDate)
    {
        DateTimeOffset start = Start(number, seedDate);
        WorkoutSession session = WorkoutSession.CreateDraft(SessionId(number));
        Require(session.Start(start));
        int setsPerActivity = SetsPerSession / ACTIVITIES;
        for (int activity = 0; activity < ACTIVITIES; activity++)
        {
            Guid activityId = Fixed(number, ACTIVITY_KIND, activity);
            Require(session.AddActivity(activityId, ExerciseSnapshot.Of(s_lifts[(number + activity) % s_lifts.Length]), []));
            for (int set = 0; set < setsPerActivity; set++)
            {
                int index = (activity * setsPerActivity) + set;
                DateTimeOffset completed = start.AddMinutes(2 + (index * 2.5));
                Require(session.RecordSet(activityId, new WorkingSet(Fixed(number, SET_KIND, index), Lift(number, index), completed)));
            }
        }

        Require(session.Complete(start + s_length));
        return session;
    }

    /// <summary>Builds the heart rate ledger of one workout: a connect event, the samples and a stop event.</summary>
    /// <param name="number">The number of the workout, from 0.</param>
    /// <param name="seedDate">The UTC date of the seed.</param>
    /// <returns>The ledger entries, in the order of receipt.</returns>
    public static IReadOnlyList<HeartRateEntry> Samples(int number, DateOnly seedDate)
    {
        DateTimeOffset start = Start(number, seedDate);
        List<HeartRateEntry> entries =
        [
            with(SamplesPerSession + 2),
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_sensor, new HeartRateReceipt(start, TimeSpan.Zero)),
        ];
        for (int sample = 1; sample <= SamplesPerSession; sample++)
        {
            TimeSpan offset = s_sampleStep * sample;
            int beatsPerMinute = 95 + ((number + (sample * 7)) % 80);
            entries.Add(HeartRateEntry.Sample(s_sensor, beatsPerMinute, SensorContact.Detected, new HeartRateReceipt(start + offset, offset)));
        }

        TimeSpan end = s_sampleStep * (SamplesPerSession + 1);
        entries.Add(HeartRateEntry.Event(HeartRateEntryKind.Stopped, s_sensor, new HeartRateReceipt(start + end, end)));
        return entries;
    }

    /// <summary>Writes the first workouts of the data set, with their heart rate ledgers, into a store.</summary>
    /// <param name="store">The store. It should be empty.</param>
    /// <param name="sessionCount">The number of workouts to write, at most <see cref="SessionCount"/>.</param>
    /// <param name="seedDate">The UTC date of the seed.</param>
    /// <param name="cancellationToken">Stops the seed between two batches.</param>
    /// <returns>A task that completes after the last durable commit.</returns>
    public static async Task SeedAsync(SqliteWorkoutStore store, int sessionCount, DateOnly seedDate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sessionCount, SessionCount);
        for (int first = 0; first < sessionCount; first += BATCH)
        {
            int last = Math.Min(first + BATCH, sessionCount);
            int from = first;
            _ = await store.UpdateAsync("seed PERF-001 workload", unit =>
            {
                for (int number = from; number < last; number++)
                {
                    WorkoutSession session = Session(number, seedDate);
                    unit.Save(session);
                    foreach (HeartRateEntry entry in Samples(number, seedDate))
                    {
                        unit.AppendHeartRate(session.Id, entry);
                    }
                }

                return true;
            }, cancellationToken).ConfigureAwait(false);
        }
    }

    private static DateTimeOffset Start(int number, DateOnly seedDate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        return new DateTimeOffset(seedDate.AddDays(number - SessionCount), s_startTime, TimeSpan.Zero);
    }

    private static SetMeasurement Lift(int number, int index)
    {
        decimal kilograms = 20m + ((number + index) % 40 * 2.5m);
        int repetitions = 5 + ((number + index) % 8);
        return Weight.TryFromKilograms(kilograms, out Weight? weight)
            && Repetitions.TryFromCount(repetitions, out Repetitions? count)
            && SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, count, duration: null, out SetMeasurement? measurement)
            ? measurement
            : throw new InvalidOperationException("The PERF-001 workload made a set that is not valid.");
    }

    private static Guid Fixed(int number, short kind, int index)
    {
        return new Guid(number, kind, (short)(0x4000 | index), 0x80, 0x50, 0x45, 0x52, 0x46, 0x30, 0x30, 0x31);
    }

    private static void Require(SessionChange change)
    {
        if (change != SessionChange.Applied)
        {
            throw new InvalidOperationException("The PERF-001 workload made a session change that is not valid.");
        }
    }
}
