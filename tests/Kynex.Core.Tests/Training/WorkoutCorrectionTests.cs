using System;
using System.IO;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>
/// AC-011 and invariant 9: a completed workout takes corrections. Each applied correction adds one to the revision and
/// changes only the values that it names.
/// </summary>
public sealed class WorkoutCorrectionTests
{
    private static readonly TimeSpan s_prague = TimeSpan.FromHours(1);
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, s_prague);

    private readonly Guid _rowId = Guid.NewGuid();
    private readonly Guid _runId = Guid.NewGuid();
    private readonly Guid _firstSet = Guid.NewGuid();
    private readonly Guid _secondSet = Guid.NewGuid();

    [Fact]
    public void AnAppliedCorrectionAddsOneToTheRevision()
    {
        WorkoutSession session = CompletedWorkout();

        SessionChange change = session.Correct(edit => edit.ReplaceNotes("Felt strong"));

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(2, session.Revision);
        Assert.Equal("Felt strong", session.Notes);
    }

    [Fact]
    public void ANewSessionHasRevisionOneAndNoNotes()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());

        Assert.Equal(1, session.Revision);
        Assert.Null(session.Notes);
        Assert.Null(session.UtcOffset);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyACompletedSessionTakesACorrection(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);
        bool ran = false;

        SessionChange change = session.Correct(edit =>
        {
            ran = true;
            return edit.ReplaceNotes("Late note");
        });

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.False(ran);
        Assert.Equal(1, session.Revision);
        Assert.Null(session.Notes);
    }

    [Fact]
    public void ARefusedCorrectionKeepsTheRevision()
    {
        WorkoutSession session = CompletedWorkout();

        SessionChange change = session.Correct(edit => edit.RemoveSet(Guid.NewGuid()));

        Assert.Equal(SessionChange.UnknownSet, change);
        Assert.Equal(1, session.Revision);
    }

    [Fact]
    public void ACorrectionInsideACorrectionIsRefused()
    {
        WorkoutSession session = CompletedWorkout();

        SessionChange change = session.Correct(edit => edit.Correct(inner => inner.ReplaceNotes("Twice")));

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.Equal(1, session.Revision);
        Assert.Null(session.Notes);
    }

    [Fact]
    public void OutsideACorrectionACompletedSessionStillRefusesEdits()
    {
        WorkoutSession session = CompletedWorkout();
        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.ReplaceNotes("Note")));

        Assert.Equal(SessionChange.InvalidState, session.AddActivity(Guid.NewGuid(), Exercises.Custom("Curl", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.InvalidState, session.RemoveSet(_firstSet));
        Assert.Equal(SessionChange.InvalidState, session.RecordCardio(_runId, distance: null, resistance: null));
        Assert.Equal(SessionChange.InvalidState, session.ReplaceNotes("Other"));
        Assert.Equal(SessionChange.InvalidState, session.MoveTimes(T0, T0.AddHours(1)));
        Assert.Equal("Note", session.Notes);
    }

    [Fact]
    public void ACorrectionAddsAForgottenExerciseWithASet()
    {
        WorkoutSession session = CompletedWorkout();
        Guid curlId = Guid.NewGuid();
        Guid setId = Guid.NewGuid();

        SessionChange change = session.Correct(edit =>
        {
            SessionChange added = edit.AddActivity(curlId, Exercises.Custom("Curl", MeasurementForm.WeightAndReps));
            return added == SessionChange.Applied
                ? edit.RecordSet(curlId, new WorkingSet(setId, Measurements.Lift(12.5m, 10), T0.AddMinutes(40)))
                : added;
        });

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal([_rowId, _runId, curlId], session.Activities.Select(static activity => activity.Id));
        Assert.Equal(setId, Assert.Single(session.Activities[2].Sets).Id);
        Assert.Equal([_firstSet, _secondSet], session.Activities[0].Sets.Select(static set => set.Id));
        Assert.Equal(WorkoutSessionState.Completed, session.State);
        Assert.Equal(2, session.Revision);
    }

    [Fact]
    public void ACorrectionAddsACardioActivity()
    {
        WorkoutSession session = CompletedWorkout();
        Guid walkId = Guid.NewGuid();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.AddCardioActivity(walkId, CardioType.Walking)));

        SessionActivity walk = session.Activities[^1];
        Assert.Equal(walkId, walk.Id);
        Assert.Equal(CardioType.Walking, walk.Cardio!.Type);
        Assert.Null(walk.CardioPeriod);
    }

    [Fact]
    public void ACorrectionMovesAndRemovesActivities()
    {
        WorkoutSession session = CompletedWorkout();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveActivity(_runId, 0)));
        Assert.Equal([_runId, _rowId], session.Activities.Select(static activity => activity.Id));

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.RemoveActivity(_runId)));
        Assert.Equal([_rowId], session.Activities.Select(static activity => activity.Id));
        Assert.Equal(3, session.Revision);
    }

    [Fact]
    public void ACorrectionCorrectsOneSetAndKeepsTheOtherSet()
    {
        WorkoutSession session = CompletedWorkout();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.CorrectSet(_secondSet, Measurements.Lift(40m, 10))));

        WorkingSet first = session.Activities[0].Sets[0];
        WorkingSet second = session.Activities[0].Sets[1];
        Assert.Equal(Measurements.Lift(50m, 10), first.Measurement);
        Assert.Equal(Measurements.Lift(40m, 10), second.Measurement);
        Assert.Equal(T0.AddMinutes(8), second.CompletedAt);
    }

    [Fact]
    public void ACorrectionRemovesASet()
    {
        WorkoutSession session = CompletedWorkout();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.RemoveSet(_firstSet)));

        Assert.Equal([_secondSet], session.Activities[0].Sets.Select(static set => set.Id));
    }

    [Fact]
    public void ACorrectionReplacesTheCardioValuesAndKeepsTheCardioPeriod()
    {
        WorkoutSession session = CompletedWorkout();
        Assert.True(Distance.TryFromMetres(5200, out Distance? distance));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(151, out HeartRateBpm? average));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(178, out HeartRateBpm? peak));

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.RecordCardio(_runId, distance, resistance: null, average, peak)));

        SessionActivity run = session.Activities[1];
        Assert.Equal(new CardioEntry(CardioType.Running, distance, resistance: null, average, peak), run.Cardio);
        Assert.Equal(new ActivePeriod(T0.AddMinutes(10), T0.AddMinutes(30)), run.CardioPeriod);
    }

    [Fact]
    public void ANewStartMovesTheWholeWorkoutAndKeepsThePause()
    {
        WorkoutSession session = CompletedWorkout();
        TimeSpan move = TimeSpan.FromHours(-22);

        SessionChange change = session.Correct(edit => edit.MoveTimes(T0 + move, T0.AddMinutes(40) + move));

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(
            [new ActivePeriod(T0 + move, T0.AddMinutes(20) + move), new ActivePeriod(T0.AddMinutes(25) + move, T0.AddMinutes(40) + move)],
            session.ActivePeriods);
        Assert.Equal([T0.AddMinutes(5) + move, T0.AddMinutes(8) + move], session.Activities[0].Sets.Select(static set => set.CompletedAt));
        Assert.Equal(new ActivePeriod(T0.AddMinutes(10) + move, T0.AddMinutes(30) + move), session.Activities[1].CardioPeriod);
        Assert.Equal(TimeSpan.FromMinutes(35), session.GetActiveDuration(DateTimeOffset.MaxValue));
        Assert.Equal(2, session.Revision);
    }

    [Fact]
    public void ANewEndMovesTheEndOfTheLastActivePeriod()
    {
        WorkoutSession session = CompletedWorkout();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveTimes(T0, T0.AddMinutes(60))));

        Assert.Equal(
            [new ActivePeriod(T0, T0.AddMinutes(20)), new ActivePeriod(T0.AddMinutes(25), T0.AddMinutes(60))],
            session.ActivePeriods);
        Assert.Equal(TimeSpan.FromMinutes(55), session.GetActiveDuration(DateTimeOffset.MaxValue));
    }

    [Fact]
    public void AShorterWorkoutKeepsTheCardioPeriodAndTheSetTimesInsideIt()
    {
        WorkoutSession session = CompletedWorkout();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveTimes(T0.AddMinutes(6), T0.AddMinutes(33))));

        Assert.Equal([T0.AddMinutes(11), T0.AddMinutes(14)], session.Activities[0].Sets.Select(static set => set.CompletedAt));
        Assert.Equal(new ActivePeriod(T0.AddMinutes(16), T0.AddMinutes(33)), session.Activities[1].CardioPeriod);
        Assert.Equal(T0.AddMinutes(33), session.ActivePeriods[^1].End);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(25)]
    public void AnEndThatIsNotAfterTheStartOfTheLastActivePeriodIsRefused(int endMinute)
    {
        WorkoutSession session = CompletedWorkout();

        SessionChange change = session.Correct(edit => edit.MoveTimes(T0, T0.AddMinutes(endMinute)));

        Assert.Equal(SessionChange.InvalidTime, change);
        Assert.Equal(T0.AddMinutes(40), session.ActivePeriods[^1].End);
        Assert.Equal(1, session.Revision);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void AnEndAtOrBeforeTheStartIsRefused(int endMinute)
    {
        WorkoutSession session = CompletedWorkout();

        SessionChange change = session.Correct(edit => edit.MoveTimes(T0, T0.AddMinutes(endMinute)));

        Assert.Equal(SessionChange.InvalidTime, change);
        Assert.Equal(T0, session.ActivePeriods[0].Start);
    }

    [Fact]
    public void ACorrectedTimeTakesTheOffsetOfTheNewStart()
    {
        WorkoutSession session = CompletedWorkout();
        TimeSpan newYork = TimeSpan.FromHours(-5);
        DateTimeOffset start = new(2026, 12, 4, 12, 0, 0, newYork);

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveTimes(start, start.AddMinutes(40))));

        Assert.Equal(newYork, session.UtcOffset);
        Assert.Equal(start, session.ActivePeriods[0].Start);
    }

    [Fact]
    public void AStartKeepsTheOffsetOfItsInstant()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());

        Assert.Equal(SessionChange.Applied, session.Start(T0));

        Assert.Equal(s_prague, session.UtcOffset);
    }

    [Fact]
    public void NotesAreTrimmedAndWhitespaceIsNoNote()
    {
        WorkoutSession session = CompletedWorkout();

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.ReplaceNotes("  Knee felt fine.  ")));
        Assert.Equal("Knee felt fine.", session.Notes);

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.ReplaceNotes(" \n ")));
        Assert.Null(session.Notes);
    }

    [Fact]
    public void NotesLongerThanTheLimitAreRefused()
    {
        WorkoutSession session = CompletedWorkout();
        string longest = new('a', WorkoutSession.MaxNotesLength);

        Assert.Equal(SessionChange.NotesTooLong, session.Correct(edit => edit.ReplaceNotes(longest + "a")));
        Assert.Null(session.Notes);

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.ReplaceNotes(longest)));
        Assert.Equal(longest, session.Notes);
    }

    [Fact]
    public void RestoreKeepsTheRevisionTheNotesAndTheOffset()
    {
        WorkoutSession session = WorkoutSession.Restore(
            Guid.NewGuid(),
            WorkoutSessionState.Completed,
            [new ActivePeriod(T0, T0.AddMinutes(30))],
            [],
            rest: null,
            new SessionMetadata(7, "Notes", s_prague));

        Assert.Equal(7, session.Revision);
        Assert.Equal("Notes", session.Notes);
        Assert.Equal(s_prague, session.UtcOffset);
    }

    [Theory]
    [InlineData(0, 3600, 1)]
    [InlineData(1, 3630, 1)]
    [InlineData(1, 15 * 3600, 1)]
    [InlineData(1, 3600, 2001)]
    public void RestoreRefusesAnInvalidRevisionOffsetOrNote(long revision, int offsetSeconds, int noteLength)
    {
        _ = Assert.Throws<InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(),
            WorkoutSessionState.Completed,
            [new ActivePeriod(T0, T0.AddMinutes(30))],
            [],
            rest: null,
            new SessionMetadata(revision, new string('a', noteLength), TimeSpan.FromSeconds(offsetSeconds))));
    }

    private static WorkoutSession SessionIn(WorkoutSessionState state)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        if (state == WorkoutSessionState.Draft)
        {
            return session;
        }

        Assert.Equal(SessionChange.Applied, session.Start(T0));
        SessionChange change = state switch
        {
            WorkoutSessionState.Paused => session.Pause(T0.AddMinutes(10)),
            WorkoutSessionState.Discarded => session.Discard(T0.AddMinutes(10)),
            WorkoutSessionState.Completed => session.Complete(T0.AddMinutes(10)),
            WorkoutSessionState.Draft or WorkoutSessionState.Active => SessionChange.Applied,
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
        Assert.Equal(SessionChange.Applied, change);
        return session;
    }

    /// <summary>
    /// A workout from 18:00 to 18:40 with a pause from 18:20 to 18:25: two rowing sets at 18:05 and 18:08, and a run
    /// from 18:10 to 18:30.
    /// </summary>
    private WorkoutSession CompletedWorkout()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Assert.Equal(SessionChange.Applied, session.AddActivity(_rowId, Exercises.Custom("Row", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.RecordSet(_rowId, new WorkingSet(_firstSet, Measurements.Lift(50m, 10), T0.AddMinutes(5))));
        Assert.Equal(SessionChange.Applied, session.RecordSet(_rowId, new WorkingSet(_secondSet, Measurements.Lift(50m, 10), T0.AddMinutes(8))));
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(_runId, CardioType.Running));
        Assert.Equal(SessionChange.Applied, session.StartCardio(_runId, T0.AddMinutes(10)));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(20)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(25)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(_runId, T0.AddMinutes(30)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(40)));
        return session;
    }
}
