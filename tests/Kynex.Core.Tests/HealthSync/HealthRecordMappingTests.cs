using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.HealthSync;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>
/// AC-030, AC-031 and invariant 9: a completed workout maps to one exercise session record and its heart rate records.
/// Each record has a stable client record ID and the workout revision as its version. A corrected time moves the heart
/// rate window. It never changes a sample.
/// </summary>
public sealed class HealthRecordMappingTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.FromHours(1));
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");
    private static readonly Guid s_sessionId = new(0x0193a5f0, 0x0000, 0x7000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01);

    [Fact]
    public void TheSessionRecordHasAStableClientRecordIdAndTheRevisionAsItsVersion()
    {
        WorkoutSession session = Workout(Strength);

        WorkoutExport export = HealthRecordMapping.Map(session, []);

        Assert.Equal(s_sessionId, export.SessionId);
        Assert.Equal(1, export.Revision);
        Assert.Equal("kynex-session-0193a5f0000070008000000000000001", export.Session.Key.ClientRecordId);
        Assert.Equal(HealthRecordKind.ExerciseSession, export.Session.Key.Kind);
        Assert.Equal(1, export.Session.Version);
    }

    [Fact]
    public void TheSessionRecordHasTheTimesTheOffsetAndAPauseSegmentForEachPause()
    {
        WorkoutSession session = Workout(Strength);

        ExerciseSessionExport record = HealthRecordMapping.Map(session, []).Session;

        Assert.Equal(T0, record.Start);
        Assert.Equal(T0.AddMinutes(40), record.End);
        Assert.Equal(TimeSpan.FromHours(1), record.UtcOffset);
        Assert.Equal([new HealthInterval(T0.AddMinutes(20), T0.AddMinutes(25))], record.Pauses);
    }

    [Fact]
    public void ACorrectionGivesTheNextVersionAndTheMovedTimes()
    {
        WorkoutSession session = Workout(Strength);
        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveTimes(T0.AddMinutes(10), T0.AddMinutes(50))));

        WorkoutExport export = HealthRecordMapping.Map(session, []);

        Assert.Equal(2, export.Revision);
        Assert.Equal(2, export.Session.Version);
        Assert.Equal("kynex-session-0193a5f0000070008000000000000001", export.Session.Key.ClientRecordId);
        Assert.Equal(T0.AddMinutes(10), export.Session.Start);
        Assert.Equal(T0.AddMinutes(50), export.Session.End);
        Assert.Equal([new HealthInterval(T0.AddMinutes(30), T0.AddMinutes(35))], export.Session.Pauses);
    }

    [Theory]
    [InlineData("strength", HealthExerciseType.StrengthTraining)]
    [InlineData("cycling", HealthExerciseType.StationaryBiking)]
    [InlineData("running", HealthExerciseType.TreadmillRunning)]
    [InlineData("walking", HealthExerciseType.Walking)]
    [InlineData("generic", HealthExerciseType.OtherWorkout)]
    [InlineData("cycling+running", HealthExerciseType.OtherWorkout)]
    [InlineData("strength+walking", HealthExerciseType.OtherWorkout)]
    [InlineData("empty", HealthExerciseType.OtherWorkout)]
    public void TheExerciseTypeFollowsTheActivities(string activities, HealthExerciseType expected)
    {
        Action<WorkoutSession>[] add = activities switch
        {
            "strength" => [Strength],
            "cycling" => [Cardio(CardioType.IndoorCycling)],
            "running" => [Cardio(CardioType.Running)],
            "walking" => [Cardio(CardioType.Walking)],
            "generic" => [Cardio(CardioType.GenericCardio)],
            "cycling+running" => [Cardio(CardioType.IndoorCycling), Cardio(CardioType.Running)],
            "strength+walking" => [Strength, Cardio(CardioType.Walking)],
            _ => [],
        };

        Assert.Equal(expected, HealthRecordMapping.Map(Workout(add), []).Session.ExerciseType);
    }

    [Fact]
    public void TwoActivitiesOfOneCardioTypeKeepThatType()
    {
        WorkoutSession session = Workout(Cardio(CardioType.Walking), Cardio(CardioType.Walking));

        Assert.Equal(HealthExerciseType.Walking, HealthRecordMapping.Map(session, []).Session.ExerciseType);
    }

    [Fact]
    public void AWorkoutWithNoOffsetHasNoOffsetInItsRecord()
    {
        WorkoutSession stored = Workout(Strength);
        WorkoutSession session = WorkoutSession.Restore(
            stored.Id,
            stored.State,
            stored.ActivePeriods,
            stored.Activities,
            rest: null,
            new SessionMetadata(stored.Revision, Notes: null, UtcOffset: null));

        Assert.Null(HealthRecordMapping.Map(session, []).Session.UtcOffset);
    }

    [Fact]
    public void HeartRateHasOnlyTheValidSamplesInsideTheActivePeriods()
    {
        WorkoutSession session = Workout(Strength);
        HeartRateEntry[] ledger =
        [
            Sample(-60, 90),
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_strap, Receipt(0)),
            Sample(0, 95),
            Sample(60, 0),
            Sample(120, 301),
            Sample(180, 120, SensorContact.NotDetected),
            Sample(240, 121, SensorContact.NotSupported),
            Sample(1320, 100),
            Sample(1500, 140),
            Sample(2399, 150),
            Sample(2400, 155),
        ];

        HeartRateExport record = Assert.Single(HealthRecordMapping.Map(session, ledger).HeartRate);

        Assert.Equal(
            [(0, 95), (240, 121), (1500, 140), (2399, 150)],
            record.Samples.Select(sample => ((int)(sample.Time - T0).TotalSeconds, sample.BeatsPerMinute)));
        Assert.Equal("kynex-hr-0193a5f0000070008000000000000001-0", record.Key.ClientRecordId);
        Assert.Equal(HealthRecordKind.HeartRate, record.Key.Kind);
        Assert.Equal(1, record.Version);
        Assert.Equal(T0, record.Start);
        Assert.Equal(T0.AddMinutes(40), record.End);
    }

    [Fact]
    public void AHeartRateRecordEndsOneSecondAfterItsLastSampleWhenTheWorkoutEndsLater()
    {
        WorkoutSession session = Workout(Strength);

        HeartRateExport record = Assert.Single(HealthRecordMapping.Map(session, [Sample(10, 100), Sample(70, 110)]).HeartRate);

        Assert.Equal(T0.AddSeconds(10), record.Start);
        Assert.Equal(T0.AddSeconds(71), record.End);
    }

    [Fact]
    public void AClockStepBackGivesSamplesInTimeOrderInsideTheirRecord()
    {
        WorkoutSession session = Workout(Strength);

        // The wall clock stepped back by 50 s after the second sample, so the ledger order is not the time order.
        HeartRateExport record = Assert.Single(HealthRecordMapping.Map(session, [Sample(100, 100), Sample(160, 110), Sample(115, 120), Sample(130, 125)]).HeartRate);

        Assert.Equal([T0.AddSeconds(100), T0.AddSeconds(115), T0.AddSeconds(130), T0.AddSeconds(160)], record.Samples.Select(static sample => sample.Time));
        Assert.Equal([100, 120, 125, 110], record.Samples.Select(static sample => sample.BeatsPerMinute));
        Assert.Equal(T0.AddSeconds(100), record.Start);
        Assert.Equal(T0.AddSeconds(161), record.End);
    }

    [Fact]
    public void SamplesWithTheSameTimeKeepTheirLedgerOrderAndEachRecordCoversItsSamples()
    {
        WorkoutSession session = Workout(Strength);
        HeartRateEntry[] ledger = [.. Enumerable.Range(0, 600).Select(index => Sample(600 - index, 100 + (index % 7))), Sample(1, 90), Sample(1, 91)];

        IReadOnlyList<HeartRateExport> records = HealthRecordMapping.Map(session, ledger).HeartRate;

        HeartRatePoint[] samples = [.. records.SelectMany(static record => record.Samples)];
        Assert.Equal(samples.OrderBy(static sample => sample.Time), samples);
        Assert.Equal([90, 91], samples.Where(static sample => sample.Time == T0.AddSeconds(1)).Select(static sample => sample.BeatsPerMinute).Skip(1));
        Assert.All(records, static record => Assert.All(record.Samples, sample => Assert.InRange(sample.Time, record.Start, record.End)));
        Assert.Equal(records, HealthRecordMapping.Map(session, ledger).HeartRate);
    }

    [Fact]
    public void ManySamplesSplitIntoRecordsOfAtMostFiveHundredWithStableIds()
    {
        WorkoutSession session = Workout(Strength);
        HeartRateEntry[] ledger = [.. Enumerable.Range(0, 1100).Select(second => Sample(second, 100 + (second % 50)))];

        IReadOnlyList<HeartRateExport> records = HealthRecordMapping.Map(session, ledger).HeartRate;

        Assert.Equal(500, HealthRecordMapping.MaxSamplesPerRecord);
        Assert.Equal([500, 500, 100], records.Select(record => record.Samples.Count));
        Assert.Equal(
            ["kynex-hr-0193a5f0000070008000000000000001-0", "kynex-hr-0193a5f0000070008000000000000001-1", "kynex-hr-0193a5f0000070008000000000000001-2"],
            records.Select(record => record.Key.ClientRecordId),
            StringComparer.Ordinal);
        Assert.Equal(T0.AddSeconds(500), records[1].Start);
        Assert.Equal(T0.AddSeconds(1000), records[1].End);
        Assert.Equal(1100, records.Sum(record => record.Samples.Count));
    }

    [Fact]
    public void AMovedStartChangesWhichSamplesExportAndNeverASample()
    {
        WorkoutSession session = Workout(Strength);
        HeartRateEntry[] ledger = [Sample(0, 95), Sample(600, 130), Sample(1500, 140), Sample(2700, 150)];
        HeartRateEntry[] before = [.. ledger];
        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveTimes(T0.AddMinutes(10), T0.AddMinutes(50))));

        HeartRateExport record = Assert.Single(HealthRecordMapping.Map(session, ledger).HeartRate);

        Assert.Equal([(600, 130), (1500, 140), (2700, 150)], record.Samples.Select(sample => ((int)(sample.Time - T0).TotalSeconds, sample.BeatsPerMinute)));
        Assert.Equal(2, record.Version);
        Assert.Equal(before, ledger);
    }

    [Fact]
    public void AWorkoutWithNoValidSampleHasNoHeartRateRecord()
    {
        Assert.Empty(HealthRecordMapping.Map(Workout(Strength), [Sample(-10, 100), Sample(10, 0)]).HeartRate);
    }

    [Fact]
    public void TheSameWorkoutAndRevisionAlwaysGiveTheSameRecords()
    {
        WorkoutSession session = Workout(Strength);
        HeartRateEntry[] ledger = [Sample(0, 95), Sample(600, 130)];

        WorkoutExport first = HealthRecordMapping.Map(session, ledger);
        WorkoutExport second = HealthRecordMapping.Map(session, ledger);

        Assert.Equal(first.Session, second.Session);
        Assert.Equal(first.HeartRate, second.HeartRate);
        Assert.Equal(first.Keys, second.Keys);
    }

    [Fact]
    public void TheKeysHaveTheSessionRecordFirstThenEachHeartRateRecord()
    {
        WorkoutSession session = Workout(Strength);

        WorkoutExport export = HealthRecordMapping.Map(session, [Sample(0, 95)]);

        Assert.Equal(
            [
                new OwnedRecordKey(HealthRecordKind.ExerciseSession, "kynex-session-0193a5f0000070008000000000000001"),
                new OwnedRecordKey(HealthRecordKind.HeartRate, "kynex-hr-0193a5f0000070008000000000000001-0"),
            ],
            export.Keys);
    }

    [Fact]
    public void TheKeysOfAWorkoutNameEachHeartRateRecordUpToACount()
    {
        Assert.Equal(
            [
                new OwnedRecordKey(HealthRecordKind.ExerciseSession, "kynex-session-0193a5f0000070008000000000000001"),
                new OwnedRecordKey(HealthRecordKind.HeartRate, "kynex-hr-0193a5f0000070008000000000000001-0"),
                new OwnedRecordKey(HealthRecordKind.HeartRate, "kynex-hr-0193a5f0000070008000000000000001-1"),
            ],
            HealthRecordMapping.Keys(s_sessionId, heartRateRecords: 2));
        Assert.Equal(
            [new OwnedRecordKey(HealthRecordKind.HeartRate, "kynex-hr-0193a5f0000070008000000000000001-2")],
            HealthRecordMapping.HeartRateKeys(s_sessionId, from: 2, to: 3));
    }

    [Fact]
    public void TheWorkoutOfAKynexSessionKeyIsReadBack()
    {
        Assert.True(HealthRecordMapping.TryReadSessionId(HealthRecordMapping.SessionKey(s_sessionId).ClientRecordId, out Guid sessionId));
        Assert.Equal(s_sessionId, sessionId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kynex-hr-0193a5f0000070008000000000000001-0")]
    [InlineData("kynex-session-0193a5f0-0000-7000-8000-000000000001")]
    [InlineData("kynex-session-")]
    [InlineData("run-0193a5f0000070008000000000000001")]
    public void AnotherIdIsNotAKynexSessionKey(string? clientRecordId)
    {
        Assert.False(HealthRecordMapping.TryReadSessionId(clientRecordId, out _));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyACompletedWorkoutMaps(WorkoutSessionState state)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(s_sessionId);
        if (state != WorkoutSessionState.Draft)
        {
            Assert.Equal(SessionChange.Applied, session.Start(T0));
        }

        if (state == WorkoutSessionState.Discarded)
        {
            Assert.Equal(SessionChange.Applied, session.Discard(T0.AddMinutes(1)));
        }

        _ = Assert.Throws<ArgumentException>(() => HealthRecordMapping.Map(session, []));
    }

    /// <summary>A workout from 18:00 to 18:40 with a pause from 18:20 to 18:25.</summary>
    /// <param name="addActivities">Each adds an activity to the draft.</param>
    private static WorkoutSession Workout(params Action<WorkoutSession>[] addActivities)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(s_sessionId);
        foreach (Action<WorkoutSession> add in addActivities)
        {
            add(session);
        }

        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(20)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(25)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(40)));
        return session;
    }

    private static void Strength(WorkoutSession session)
    {
        Assert.Equal(SessionChange.Applied, session.AddActivity(Guid.NewGuid(), BuiltInExercises.All[0]));
    }

    private static Action<WorkoutSession> Cardio(CardioType type)
    {
        return session => Assert.Equal(SessionChange.Applied, session.AddCardioActivity(Guid.NewGuid(), type));
    }

    private static HeartRateEntry Sample(int seconds, int beatsPerMinute, SensorContact contact = SensorContact.Detected)
    {
        return HeartRateEntry.Sample(s_strap, beatsPerMinute, contact, Receipt(seconds));
    }

    private static HeartRateReceipt Receipt(int seconds)
    {
        return new HeartRateReceipt(T0.AddSeconds(seconds), TimeSpan.FromSeconds(1000 + seconds));
    }
}
