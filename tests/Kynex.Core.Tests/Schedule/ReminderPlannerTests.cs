using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.Core.Tests.Schedule;

/// <summary>
/// AC-023: which reminder is due, which one is next, and which one stays silent. The planner reads the instant and the
/// zone that the caller gives, so each case is exact.
/// </summary>
public sealed class ReminderPlannerTests
{
    private static readonly DateTimeOffset s_saturdayEvening = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WithTheRemindersOffNothingIsDueAndNothingIsNext()
    {
        Scenario scenario = new(remindersEnabled: false);
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);
        _ = scenario.Add(DayOfWeek.Monday, 7, 30);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Empty(plan.Due);
        Assert.Null(plan.Next);
    }

    [Fact]
    public void AnAssignmentWithNoTimeHasNoReminder()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, time: null);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Empty(plan.Due);
        Assert.Null(plan.Next);
    }

    [Fact]
    public void TheNextReminderIsTheNextDateWithTheWeekdayAtTheUserTime()
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Monday, 7, 30, "Pull day");

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Empty(plan.Due);
        ReminderOccurrence next = Assert.IsType<ReminderOccurrence>(plan.Next);
        Assert.Equal(id, next.AssignmentId);
        Assert.Equal("Pull day", next.RoutineName);
        Assert.Equal(new DateOnly(2026, 12, 7), next.Date);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 7, 30, 0, TimeSpan.Zero), next.Due);
    }

    [Fact]
    public void ATimeLaterTodayIsNextToday()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 19, 0);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero), plan.Next!.Due);
    }

    [Fact]
    public void ATimeThatPassedMoreThanTheToleranceAgoIsNextWeek()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 16, 30);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Empty(plan.Due);
        Assert.Equal(new DateOnly(2026, 12, 12), plan.Next!.Date);
    }

    [Fact]
    public void TheReminderTimeIsOnTheWallClockOfTheZone()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Monday, 7, 30);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening, TestZones.Fixed(10));

        Assert.Equal(new DateOnly(2026, 12, 7), plan.Next!.Date);
        Assert.Equal(new DateTimeOffset(2026, 12, 6, 21, 30, 0, TimeSpan.Zero), plan.Next.Due);
    }

    [Fact]
    public void AZoneChangeMovesTheNextInstantToTheNewLocalTime()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 19, 0);
        DateTimeOffset beforeTheChange = scenario.Plan(s_saturdayEvening, TimeZoneInfo.Utc).Next!.Due;

        DateTimeOffset afterTheChange = scenario.Plan(s_saturdayEvening, TestZones.Fixed(-5)).Next!.Due;

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero), beforeTheChange);
        Assert.Equal(new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero), afterTheChange);
    }

    [Fact]
    public void ASkippedOccurrenceIsNeitherNextNorDue()
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Saturday, 19, 0);
        _ = scenario.Schedule.Skip(id, new DateOnly(2026, 12, 5));

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(new DateOnly(2026, 12, 12), plan.Next!.Date);
        Assert.Empty(scenario.Plan(s_saturdayEvening.AddHours(1)).Due);
    }

    [Fact]
    public void ADecidedOccurrenceIsNeitherNextNorDueAgainEvenWhenTheClockMovesBack()
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Saturday, 18, 0);
        scenario.Decided.Add(new OccurrenceKey(id, new DateOnly(2026, 12, 5)));

        Assert.Empty(scenario.Plan(s_saturdayEvening.AddMinutes(5)).Due);
        ReminderPlan backInTime = scenario.Plan(s_saturdayEvening.AddHours(-1));
        Assert.Empty(backInTime.Due);
        Assert.Equal(new DateOnly(2026, 12, 12), backInTime.Next!.Date);
    }

    [Fact]
    public void ACompletedWorkoutOnTheDateTakesTheOccurrenceOutOfNext()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 19, 0);
        scenario.Completed.Add(new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero));

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(new DateOnly(2026, 12, 12), plan.Next!.Date);
    }

    [Fact]
    public void AWorkoutOnAnotherDateDoesNotCompleteTheOccurrence()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 19, 0);
        scenario.Completed.Add(new DateTimeOffset(2026, 12, 4, 20, 0, 0, TimeSpan.Zero));

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(new DateOnly(2026, 12, 5), plan.Next!.Date);
    }

    [Fact]
    public void TheDateOfAWorkoutIsTheLocalDateOfItsStart()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Sunday, 19, 0);
        scenario.Completed.Add(new DateTimeOffset(2026, 12, 5, 23, 30, 0, TimeSpan.Zero));

        ReminderPlan inUtc = scenario.Plan(s_saturdayEvening, TimeZoneInfo.Utc);
        ReminderPlan inPlusTwo = scenario.Plan(s_saturdayEvening, TestZones.Fixed(2));

        Assert.Equal(new DateOnly(2026, 12, 6), inUtc.Next!.Date);
        Assert.Equal(new DateOnly(2026, 12, 13), inPlusTwo.Next!.Date);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(10, true)]
    [InlineData(31, true)]
    [InlineData(59, true)]
    [InlineData(69, true)]
    [InlineData(70, false)]
    [InlineData(71, false)]
    public void AReminderShowsLateInsideTheWindowOfAnInexactAlarm(int minutesLate, bool due)
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Saturday, 18, 0);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening.AddMinutes(minutesLate));

        Assert.Equal(due ? 1 : 0, plan.Due.Count);
        Assert.All(plan.Due, item => Assert.Equal(id, item.Occurrence.AssignmentId));
    }

    [Theory]
    [InlineData(true, 70)]
    [InlineData(true, 200)]
    [InlineData(false, 70)]
    [InlineData(false, 90)]
    public void AReminderThatIsTooLateIsExpiredAsTooLateAndIsNotNext(bool catchUp, int minutesLate)
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Saturday, 18, 0);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening.AddMinutes(minutesLate), catchUp: catchUp);

        Assert.Empty(plan.Due);
        DueReminder expired = Assert.Single(plan.Expired);
        Assert.Equal((id, new DateOnly(2026, 12, 5), ReminderSuppression.TooLate), (expired.Occurrence.AssignmentId, expired.Occurrence.Date, expired.Suppression));
        Assert.Equal(new DateOnly(2026, 12, 12), plan.Next!.Date);
    }

    [Fact]
    public void AnExpiredReminderOfADateThatTheUserTrainedIsCompletedAndNotTooLate()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);
        scenario.Completed.Add(s_saturdayEvening.AddMinutes(-30));

        ReminderPlan plan = scenario.Plan(s_saturdayEvening.AddMinutes(100));

        Assert.Equal(ReminderSuppression.Completed, Assert.Single(plan.Expired).Suppression);
    }

    [Fact]
    public void WithoutCatchUpAPendingReminderStaysNextAndNothingIsDue()
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Saturday, 18, 0);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening.AddMinutes(7), catchUp: false);

        Assert.Empty(plan.Due);
        Assert.Empty(plan.Expired);
        ReminderOccurrence next = Assert.IsType<ReminderOccurrence>(plan.Next);
        Assert.Equal((id, new DateOnly(2026, 12, 5)), (next.AssignmentId, next.Date));
        Assert.Equal(s_saturdayEvening, next.Due);
    }

    [Fact]
    public void APendingReminderOfADateThatTheUserTrainedIsNotNext()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);
        scenario.Completed.Add(s_saturdayEvening.AddMinutes(-30));

        ReminderPlan plan = scenario.Plan(s_saturdayEvening.AddMinutes(7), catchUp: false);

        Assert.Equal(new DateOnly(2026, 12, 12), plan.Next!.Date);
    }

    [Fact]
    public void PassedFindsTheUndecidedOccurrencesWhoseTimeIsBeforeTheInstant()
    {
        Scenario scenario = new();
        Guid passed = scenario.Add(DayOfWeek.Saturday, 18, 0);
        _ = scenario.Add(DayOfWeek.Saturday, 19, 0, "Later");
        Guid decided = scenario.Add(DayOfWeek.Friday, 23, 0, "Decided");
        Guid skipped = scenario.Add(DayOfWeek.Friday, 22, 0, "Skipped");
        scenario.Decided.Add(new OccurrenceKey(decided, new DateOnly(2026, 12, 4)));
        _ = scenario.Schedule.Skip(skipped, new DateOnly(2026, 12, 4));

        IReadOnlyList<ReminderOccurrence> found = scenario.Passed(s_saturdayEvening.AddMinutes(5));

        Assert.Equal(passed, Assert.Single(found).AssignmentId);
    }

    [Fact]
    public void PassedDoesNotFindAnOccurrenceAtTheInstantItself()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);

        Assert.Empty(scenario.Passed(s_saturdayEvening));
    }

    [Fact]
    public void PassedCanLookAtOneAssignmentAndFindsNothingWithTheRemindersOff()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 17, 0, "First");
        Guid second = scenario.Add(DayOfWeek.Saturday, 17, 30, "Second");

        Assert.Equal(second, Assert.Single(scenario.Passed(s_saturdayEvening, second)).AssignmentId);

        Scenario off = new(remindersEnabled: false);
        _ = off.Add(DayOfWeek.Saturday, 17, 0);
        Assert.Empty(off.Passed(s_saturdayEvening));
    }

    [Fact]
    public void ADueReminderHasNoSuppressionByDefault()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(ReminderSuppression.None, Assert.Single(plan.Due).Suppression);
    }

    [Fact]
    public void AnOpenWorkoutSuppressesADueReminder()
    {
        Scenario scenario = new() { WorkoutOpen = true };
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(ReminderSuppression.WorkoutOpen, Assert.Single(plan.Due).Suppression);
    }

    [Fact]
    public void ACompletedWorkoutOnTheDateSuppressesADueReminder()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Saturday, 18, 0);
        scenario.Completed.Add(new DateTimeOffset(2026, 12, 5, 7, 0, 0, TimeSpan.Zero));

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(ReminderSuppression.Completed, Assert.Single(plan.Due).Suppression);
    }

    [Fact]
    public void TwoAssignmentsAtOneInstantAreBothDue()
    {
        Scenario scenario = new();
        Guid first = scenario.Add(DayOfWeek.Saturday, 18, 0, "Arms");
        Guid second = scenario.Add(DayOfWeek.Saturday, 18, 0, "Legs");

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(new[] { first, second }.Order(), plan.Due.Select(static item => item.Occurrence.AssignmentId).Order());
    }

    [Fact]
    public void AReminderJustBeforeMidnightIsStillDueAfterMidnight()
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Friday, 23, 50);

        ReminderPlan plan = scenario.Plan(new DateTimeOffset(2026, 12, 5, 0, 10, 0, TimeSpan.Zero));

        ReminderOccurrence due = Assert.Single(plan.Due).Occurrence;
        Assert.Equal((id, new DateOnly(2026, 12, 4)), (due.AssignmentId, due.Date));
    }

    [Fact]
    public void ANextReminderIsTheEarliestOfSeveral()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Wednesday, 7, 0);
        Guid earliest = scenario.Add(DayOfWeek.Monday, 6, 0);
        _ = scenario.Add(DayOfWeek.Monday, 6, 30);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Equal(earliest, plan.Next!.AssignmentId);
    }

    [Fact]
    public void ATimeInADaylightSavingGapUsesTheOffsetBeforeTheGap()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Sunday, 2, 30);

        ReminderPlan plan = scenario.Plan(new DateTimeOffset(2026, 3, 28, 12, 0, 0, TimeSpan.Zero), TestZones.CentralEurope);

        Assert.Equal(new DateOnly(2026, 3, 29), plan.Next!.Date);
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero), plan.Next.Due);
    }

    [Fact]
    public void ATimeThatHappensTwiceIsTheEarlierInstant()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Sunday, 2, 30);

        ReminderPlan plan = scenario.Plan(new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero), TestZones.CentralEurope);

        Assert.Equal(new DateOnly(2026, 10, 25), plan.Next!.Date);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), plan.Next.Due);
    }

    [Fact]
    public void ATimeAfterAChangeOfTheOffsetKeepsTheLocalTime()
    {
        Scenario scenario = new();
        _ = scenario.Add(DayOfWeek.Sunday, 8, 0);

        ReminderPlan summer = scenario.Plan(new DateTimeOffset(2026, 3, 28, 12, 0, 0, TimeSpan.Zero), TestZones.CentralEurope);
        ReminderPlan winter = scenario.Plan(new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero), TestZones.CentralEurope);

        Assert.Equal(new DateTimeOffset(2026, 3, 29, 6, 0, 0, TimeSpan.Zero), summer.Next!.Due);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 7, 0, 0, TimeSpan.Zero), winter.Next!.Due);
    }

    [Fact]
    public void AnAssignmentWhoseRoutineHasNoNameIsLeftOut()
    {
        Scenario scenario = new();
        Guid id = scenario.Add(DayOfWeek.Saturday, 18, 0);
        _ = scenario.Names.Remove(scenario.Schedule.Assignments.Single(assignment => assignment.Id == id).RoutineId);

        ReminderPlan plan = scenario.Plan(s_saturdayEvening);

        Assert.Empty(plan.Due);
        Assert.Null(plan.Next);
    }

    private sealed class Scenario
    {
        public Scenario(bool remindersEnabled = true)
        {
            Schedule.SetRemindersEnabled(remindersEnabled);
        }

        public WeeklySchedule Schedule { get; } = WeeklySchedule.Create();

        public Dictionary<Guid, string> Names { get; } = [];

        public List<OccurrenceKey> Decided { get; } = [];

        public List<DateTimeOffset> Completed { get; } = [];

        public bool WorkoutOpen { get; init; }

        public Guid Add(DayOfWeek day, int hour, int minute, string name = "Legs")
        {
            return Add(day, new TimeOnly(hour, minute), name);
        }

        public Guid Add(DayOfWeek day, TimeOnly? time, string name = "Legs")
        {
            Guid routineId = Guid.NewGuid();
            Guid id = Guid.NewGuid();
            Names[routineId] = name;
            Assert.Equal(ScheduleChange.Applied, Schedule.Assign(id, routineId, day));
            Assert.Equal(ScheduleChange.Applied, Schedule.SetReminderTime(id, time));
            return id;
        }

        public ReminderPlan Plan(DateTimeOffset now, TimeZoneInfo? zone = null, bool catchUp = true)
        {
            return ReminderPlanner.Plan(Input(), now, zone ?? TimeZoneInfo.Utc, catchUp);
        }

        public IReadOnlyList<ReminderOccurrence> Passed(DateTimeOffset now, Guid? assignmentId = null)
        {
            return ReminderPlanner.Passed(Input(), now, TimeZoneInfo.Utc, assignmentId);
        }

        private ReminderInput Input()
        {
            return new ReminderInput(Schedule, Names, Decided, Completed, WorkoutOpen);
        }
    }
}
