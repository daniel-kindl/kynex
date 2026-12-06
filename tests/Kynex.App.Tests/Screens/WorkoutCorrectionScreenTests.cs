using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-011 (`UI`) and the remove questions of AC-013: Edit on the detail opens the correction of a finished workout.
/// Each saved correction changes the store, and the detail shows the new values after back. A remove asks first, and
/// Cancel or back changes nothing. A value that is not valid shows a status and changes nothing.
/// </summary>
public sealed class WorkoutCorrectionScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task EditOnTheDetailOpensTheCorrectionWithTheStoredValues()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);

        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        Assert.Equal(sessionId, correction.SessionId);
        Assert.Equal("12/5/2026", correction.DateText);
        Assert.Equal("18:00", correction.StartText);
        Assert.Equal("18:04", correction.EndText);
        Assert.Equal(string.Empty, correction.NotesText);
        ActivityItem squat = Assert.Single(correction.Activities);
        Assert.Same(squat, correction.Selected);
        Assert.Equal(2, squat.Sets.Count);
        Assert.True(correction.IsStrengthSelected);
        Assert.Equal("[AddSet]", correction.SaveSetLabel);
    }

    [Fact]
    public async Task ASavedDateAndTimeMoveTheWorkoutAndTheDetailShowsThemAfterBack()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.DateText = "12/4/2026";
        correction.StartText = "07:00";
        correction.EndText = "07:30";

        await correction.SaveTimesCommand.ExecuteAsync();

        Assert.False(correction.HasStatus);
        WorkoutSession stored = await FindAsync(sessionId);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 7, 0, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 7, 30, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(2, stored.Revision);
        await correction.BackCommand.ExecuteAsync();
        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal(["12/4/2026", "07:00", "07:30"], detail.Overview.Take(3).Select(static line => line.Value), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ATimeCorrectionRecalculatesTheActiveAndThePausedTime()
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        _workspace.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.PauseAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.ResumeAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        await _workspace.WhenSettledAsync();
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.DateText = "12/4/2026";
        correction.StartText = "07:00";
        correction.EndText = "07:30";

        await correction.SaveTimesCommand.ExecuteAsync();

        Assert.False(correction.HasStatus);
        await correction.BackCommand.ExecuteAsync();
        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal("28:00", detail.DurationText);
        Assert.Equal("2:00", detail.Overview[3].Value);
        Assert.True(await _navigator.GoBackAsync());
        Assert.Equal("28:00", Assert.IsType<HistoryViewModel>(_navigator.Current).Workouts()[0].Duration);
    }

    [Fact]
    public async Task AnEndBeforeTheStartIsOnTheNextDay()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.DateText = "12/4/2026";
        correction.StartText = "23:50";
        correction.EndText = "00:20";

        await correction.SaveTimesCommand.ExecuteAsync();

        WorkoutSession stored = await FindAsync(sessionId);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 0, 20, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal("00:20", correction.EndText);
        Assert.Equal("12/4/2026", correction.DateText);
    }

    [Theory]
    [InlineData("13/45/2026", "18:00", "18:04")]
    [InlineData("12/5/2026", "6 pm", "18:04")]
    [InlineData("12/5/2026", "18:00", "")]
    [InlineData("12/5/2026", "18:00", "23:00")]
    [InlineData("12/31/9999", "18:00", "17:00")]
    [InlineData("1/1/0001", "00:10", "00:20")]
    [InlineData("12/31/1999", "18:00", "18:30")]
    public async Task ADateOrTimeThatIsNotValidShowsAStatusAndChangesNothing(string date, string start, string end)
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.DateText = date;
        correction.StartText = start;
        correction.EndText = end;

        await correction.SaveTimesCommand.ExecuteAsync();

        Assert.Equal("[StatusInvalidTime]", correction.Status);
        Assert.Equal(1, (await FindAsync(sessionId)).Revision);
        Assert.Equal(end, correction.EndText);
    }

    [Fact]
    public async Task SavedNotesAreTrimmedAndShowInTheDetail()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.NotesText = "  Felt strong  ";

        await correction.SaveNotesCommand.ExecuteAsync();

        Assert.Equal("Felt strong", (await FindAsync(sessionId)).Notes);
        Assert.Equal("Felt strong", correction.NotesText);
        await correction.BackCommand.ExecuteAsync();
        Assert.Equal("Felt strong", Assert.IsType<WorkoutDetailViewModel>(_navigator.Current).NotesText);
    }

    [Fact]
    public async Task ACorrectedSetKeepsItsTimeAndChangesItsValues()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        WorkingSet before = (await FindAsync(sessionId)).Activities[0].Sets[0];

        await correction.Selected!.Sets[0].EditCommand.ExecuteAsync();
        Assert.True(correction.IsCorrecting);
        Assert.Equal("[SaveCorrection]", correction.SaveSetLabel);
        Assert.Equal("100", correction.Entry.WeightText);
        correction.Entry.WeightText = "110";
        await correction.SaveSetCommand.ExecuteAsync();

        Assert.False(correction.IsCorrecting);
        WorkingSet after = (await FindAsync(sessionId)).Activities[0].Sets[0];
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.CompletedAt, after.CompletedAt);
        Assert.Equal(110m, after.Measurement.Weight!.Kilograms);
        Assert.Equal("110 kg × 5", correction.Selected!.Sets[0].Values);
    }

    [Fact]
    public async Task AnAddedSetGetsTheEndOfTheWorkout()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.Entry.WeightText = "60";
        correction.Entry.RepsText = "8";

        await correction.SaveSetCommand.ExecuteAsync();

        WorkoutSession stored = await FindAsync(sessionId);
        WorkingSet added = stored.Activities[0].Sets[^1];
        Assert.Equal(3, stored.Activities[0].Sets.Count);
        Assert.Equal(stored.EndedAt, added.CompletedAt);
        Assert.Equal(3, correction.Selected!.Sets.Count);
    }

    [Fact]
    public async Task ASetThatIsNotValidShowsAStatusAndChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        correction.Entry.RepsText = "many";

        await correction.SaveSetCommand.ExecuteAsync();

        Assert.Equal("[StatusInvalidSet]", correction.InputStatus);
        Assert.Equal(1, (await FindAsync(sessionId)).Revision);
    }

    [Fact]
    public async Task AnAddedExerciseAndAMovedActivityChangeTheStore()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        await correction.OpenPickerCommand.ExecuteAsync();
        Assert.True(correction.HasOverlay);
        await correction.AddExerciseAsync(TestWorkspace.Bench);
        Assert.False(correction.IsPickerOpen);
        Assert.Equal("Bench press", correction.Selected!.Name);
        await correction.Activities[1].MoveUpCommand.ExecuteAsync();

        WorkoutSession stored = await FindAsync(sessionId);
        Assert.Equal(["Bench press", "Back squat"], stored.Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
        Assert.Equal(3, stored.Revision);
        Assert.Equal(["Bench press", "Back squat"], correction.Activities.Select(static item => item.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ARemovedActivityAsksFirstAndCancelChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        await correction.Activities[0].RemoveCommand.ExecuteAsync();
        Confirmation question = Assert.IsType<Confirmation>(correction.Confirmation);
        Assert.True(question.IsDestructive);
        Assert.False(correction.ShowsForm);
        await question.CancelCommand.ExecuteAsync();

        Assert.Null(correction.Confirmation);
        _ = Assert.Single((await FindAsync(sessionId)).Activities);
        Assert.Equal(1, (await FindAsync(sessionId)).Revision);

        await correction.Activities[0].RemoveCommand.ExecuteAsync();
        await correction.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Empty((await FindAsync(sessionId)).Activities);
        Assert.Empty(correction.Activities);
        Assert.Null(correction.Selected);
    }

    [Fact]
    public async Task ARemovedSetAsksFirstAndBackChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        await correction.Selected!.Sets[0].RemoveCommand.ExecuteAsync();
        Assert.NotNull(correction.Confirmation);
        Assert.True(await _navigator.GoBackAsync());

        Assert.Same(correction, _navigator.Current);
        Assert.Null(correction.Confirmation);
        Assert.Equal(2, (await FindAsync(sessionId)).Activities[0].Sets.Count);

        await correction.Selected!.Sets[0].RemoveCommand.ExecuteAsync();
        await correction.Confirmation!.ConfirmCommand.ExecuteAsync();

        _ = Assert.Single((await FindAsync(sessionId)).Activities[0].Sets);
        Assert.Equal(2, (await FindAsync(sessionId)).Revision);
    }

    [Fact]
    public async Task TheCardioValuesOfAWorkoutAreCorrected()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        await correction.AddCardioAsync(CardioType.Running);
        Assert.True(correction.IsCardioSelected);
        correction.Cardio.DistanceText = "5";
        correction.Cardio.ResistanceText = string.Empty;
        correction.Cardio.AverageHeartRateText = "150";
        correction.Cardio.PeakHeartRateText = "172";

        await correction.SaveCardioCommand.ExecuteAsync();

        CardioEntry cardio = (await FindAsync(sessionId)).Activities[1].Cardio!;
        Assert.Equal(5000, cardio.Distance!.Metres);
        Assert.Null(cardio.Resistance);
        Assert.Equal(150, cardio.AverageHeartRate!.BeatsPerMinute);
        Assert.Equal(172, cardio.PeakHeartRate!.BeatsPerMinute);
        Assert.Equal("172", correction.Cardio.PeakHeartRateText);
    }

    [Fact]
    public async Task ARejectedSetErrorGoesWhenAnotherActivityIsSelected()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        await correction.AddCardioAsync(CardioType.Walking);
        await correction.Activities[0].SelectCommand.ExecuteAsync();
        correction.Entry.RepsText = "many";
        await correction.SaveSetCommand.ExecuteAsync();
        Assert.True(correction.HasInputStatus);

        await correction.Activities[1].SelectCommand.ExecuteAsync();

        Assert.False(correction.HasInputStatus);
    }

    [Fact]
    public async Task ACardioValueThatIsNotValidShowsAStatusAndChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        await correction.AddCardioAsync(CardioType.Walking);
        long revision = (await FindAsync(sessionId)).Revision;
        correction.Cardio.PeakHeartRateText = "400";

        await correction.SaveCardioCommand.ExecuteAsync();

        Assert.Equal("[StatusInvalidCardioCorrection]", correction.InputStatus);
        Assert.Equal(revision, (await FindAsync(sessionId)).Revision);
    }

    private async Task<WorkoutSession> FindAsync(Guid sessionId)
    {
        return (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
    }

    private async Task<WorkoutCorrectionViewModel> OpenCorrectionAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        await Assert.IsType<HistoryViewModel>(_navigator.Current).Workouts()[0].OpenCommand.ExecuteAsync().ConfigureAwait(false);
        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        await detail.EditCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutCorrectionViewModel>(_navigator.Current);
    }
}
