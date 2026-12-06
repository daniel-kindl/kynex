using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.HealthSync;

/// <summary>
/// Maps a completed Kynex workout to its Health Connect records (R-030, HC-001 step 4). The client record IDs depend only
/// on the workout identifier, and the version is the workout revision. So the same workout and revision always give the
/// same records, and a repeated write creates no duplicate.
/// </summary>
public static class HealthRecordMapping
{
    private const int MAX_SAMPLES_PER_RECORD = 500;
    private const int MIN_BEATS_PER_MINUTE = 1;
    private const int MAX_BEATS_PER_MINUTE = 300;
    private const string SESSION_PREFIX = "kynex-session-";
    private const string HEART_RATE_PREFIX = "kynex-hr-";

    private static readonly TimeSpan s_sampleLength = TimeSpan.FromSeconds(1);

    /// <summary>Gets the largest number of samples in one heart rate record.</summary>
    public static int MaxSamplesPerRecord => MAX_SAMPLES_PER_RECORD;

    /// <summary>
    /// Maps a completed workout and its heart rate ledger to records. The heart rate records have the valid samples of the
    /// inclusion window: 1 to 300 bpm, with a contact that is not "not detected".
    /// </summary>
    /// <param name="session">The completed workout.</param>
    /// <param name="ledger">The heart rate ledger of the workout.</param>
    /// <returns>The records of the current revision.</returns>
    /// <exception cref="ArgumentException">The workout is not completed.</exception>
    public static WorkoutExport Map(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ledger);
        if (session.State != WorkoutSessionState.Completed || session.StartedAt is not { } start || session.EndedAt is not { } end)
        {
            throw new ArgumentException("Only a completed workout has Health Connect records.", nameof(session));
        }

        ExerciseSessionExport record = new(
            SessionKey(session.Id),
            session.Revision,
            start,
            end,
            session.UtcOffset,
            ExerciseType(session.Activities),
            Pauses(session.ActivePeriods));
        // Health Connect refuses a sample outside its record. The ledger is in the order of receipt, and a wall clock that
        // steps back gives a later sample an earlier time, so the samples go in time order. The sort is stable: samples
        // with the same time keep their ledger order, so the same ledger always gives the same records.
        HeartRatePoint[] samples = [.. HeartRateWindow.Samples(session, ledger)
            .Where(IsValid)
            .Select(static entry => new HeartRatePoint(entry.Receipt.Utc, entry.BeatsPerMinute!.Value))
            .OrderBy(static point => point.Time)];
        HeartRateExport[] heartRate = [.. samples
            .Chunk(MAX_SAMPLES_PER_RECORD)
            .Select((chunk, index) => HeartRateRecord(session, end, chunk, index))];
        return new WorkoutExport(session.Id, session.Revision, record, heartRate);
    }

    /// <summary>Gets the key of the exercise session record of a workout.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <returns>The key.</returns>
    public static OwnedRecordKey SessionKey(Guid sessionId)
    {
        return new OwnedRecordKey(HealthRecordKind.ExerciseSession, SESSION_PREFIX + Id(sessionId));
    }

    /// <summary>Reads the workout of the client record ID of a Kynex exercise session record.</summary>
    /// <param name="clientRecordId">The client record ID, or null.</param>
    /// <param name="sessionId">The workout, when the ID has the form of a Kynex exercise session record.</param>
    /// <returns>True when the ID has the form of a Kynex exercise session record.</returns>
    public static bool TryReadSessionId(string? clientRecordId, out Guid sessionId)
    {
        sessionId = Guid.Empty;
        return clientRecordId?.StartsWith(SESSION_PREFIX, StringComparison.Ordinal) == true
            && Guid.TryParseExact(clientRecordId.AsSpan(SESSION_PREFIX.Length), "N", out sessionId);
    }

    /// <summary>Gets the keys of a workout: the exercise session record, then each heart rate record up to a count.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="heartRateRecords">The number of heart rate records.</param>
    /// <returns>The keys.</returns>
    public static IReadOnlyList<OwnedRecordKey> Keys(Guid sessionId, int heartRateRecords)
    {
        return [SessionKey(sessionId), .. HeartRateKeys(sessionId, 0, heartRateRecords)];
    }

    /// <summary>Gets the keys of the heart rate records of a workout from one index up to, but not at, another.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="from">The first index.</param>
    /// <param name="to">The index after the last.</param>
    /// <returns>The keys, or none when the second index is not larger.</returns>
    public static IReadOnlyList<OwnedRecordKey> HeartRateKeys(Guid sessionId, int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        return to <= from ? [] : [.. Enumerable.Range(from, to - from).Select(index => HeartRateKey(sessionId, index))];
    }

    private static OwnedRecordKey HeartRateKey(Guid sessionId, int index)
    {
        return new OwnedRecordKey(HealthRecordKind.HeartRate, string.Create(CultureInfo.InvariantCulture, $"{HEART_RATE_PREFIX}{Id(sessionId)}-{index}"));
    }

    private static string Id(Guid sessionId)
    {
        return sessionId.ToString("N", CultureInfo.InvariantCulture);
    }

    private static bool IsValid(HeartRateEntry entry)
    {
        return entry.BeatsPerMinute is >= MIN_BEATS_PER_MINUTE and <= MAX_BEATS_PER_MINUTE && entry.Contact != SensorContact.NotDetected;
    }

    private static HeartRateExport HeartRateRecord(WorkoutSession session, DateTimeOffset workoutEnd, HeartRatePoint[] chunk, int index)
    {
        DateTimeOffset afterLast = chunk[^1].Time + s_sampleLength;
        return new HeartRateExport(
            HeartRateKey(session.Id, index),
            session.Revision,
            chunk[0].Time,
            afterLast < workoutEnd ? afterLast : workoutEnd,
            chunk);
    }

    private static HealthExerciseType ExerciseType(IReadOnlyList<SessionActivity> activities)
    {
        if (activities.Count == 0)
        {
            return HealthExerciseType.OtherWorkout;
        }

        if (activities.All(static activity => !activity.IsCardio))
        {
            return HealthExerciseType.StrengthTraining;
        }

        CardioType[] types = [.. activities.Select(static activity => activity.Cardio?.Type).OfType<CardioType>().Distinct()];
        return types.Length == 1 && activities.All(static activity => activity.IsCardio) ? CardioExerciseType(types[0]) : HealthExerciseType.OtherWorkout;
    }

    private static HealthExerciseType CardioExerciseType(CardioType type)
    {
        return type switch
        {
            CardioType.IndoorCycling => HealthExerciseType.StationaryBiking,
            CardioType.Running => HealthExerciseType.TreadmillRunning,
            CardioType.Walking => HealthExerciseType.Walking,
            CardioType.GenericCardio => HealthExerciseType.OtherWorkout,
            _ => HealthExerciseType.OtherWorkout,
        };
    }

    private static HealthInterval[] Pauses(IReadOnlyList<ActivePeriod> periods)
    {
        List<HealthInterval> pauses = [];
        for (int index = 1; index < periods.Count; index++)
        {
            if (periods[index - 1].End is { } pauseStart && pauseStart < periods[index].Start)
            {
                pauses.Add(new HealthInterval(pauseStart, periods[index].Start));
            }
        }

        return [.. pauses];
    }
}
