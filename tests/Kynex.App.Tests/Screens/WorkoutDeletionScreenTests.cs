using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-013 (`UI`): Delete on the detail asks a named question with a danger action. Cancel and Android back change
/// nothing. Confirm deletes the workout, keeps a tombstone and shows History without it.
/// </summary>
public sealed class WorkoutDeletionScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task DeleteAsksANamedQuestionWithADangerAction()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutDetailViewModel detail = await OpenDetailAsync();

        await detail.DeleteCommand.ExecuteAsync();

        Confirmation question = Assert.IsType<Confirmation>(detail.Confirmation);
        Assert.True(question.IsDestructive);
        Assert.Equal("Delete the workout of 12/5/2026 at 18:00?", question.Title);
        Assert.Equal("[ConfirmDeleteWorkout]", question.ConfirmLabel);
        Assert.True(detail.HasOverlay);
        Assert.False(detail.ShowsDetail);
    }

    [Fact]
    public async Task CancelChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        await detail.DeleteCommand.ExecuteAsync();

        await detail.Confirmation!.CancelCommand.ExecuteAsync();

        Assert.Null(detail.Confirmation);
        Assert.Same(detail, _navigator.Current);
        await AssertUnchangedAsync(sessionId);
    }

    [Fact]
    public async Task AndroidBackClosesTheQuestionAndChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        await detail.DeleteCommand.ExecuteAsync();

        Assert.True(await _navigator.GoBackAsync());

        Assert.Null(detail.Confirmation);
        Assert.Same(detail, _navigator.Current);
        await AssertUnchangedAsync(sessionId);
    }

    [Fact]
    public async Task ConfirmDeletesTheWorkoutAndShowsHistoryWithoutIt()
    {
        Guid kept = await _workspace.FinishedWorkoutAsync(sets: 1);
        Guid deleted = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        Assert.Equal(deleted, detail.SessionId);
        await detail.DeleteCommand.ExecuteAsync();

        await detail.Confirmation!.ConfirmCommand.ExecuteAsync();

        HistoryViewModel history = Assert.IsType<HistoryViewModel>(_navigator.Current);
        Assert.Equal([kept], history.Workouts.Select(static item => item.SessionId));
        Assert.Null(history.FocusTarget);
        Assert.Null(await _workspace.Services.Sessions.FindAsync(deleted, TestWorkspace.Cancel));
        WorkoutTombstone tombstone = Assert.Single(await _workspace.Services.Sessions.ListTombstonesAsync(TestWorkspace.Cancel));
        Assert.Equal(deleted, tombstone.SessionId);
        Assert.Equal(2, tombstone.Revision);
    }

    [Fact]
    public async Task AFailedDeletionShowsAStatusAndKeepsTheWorkout()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        await detail.DeleteCommand.ExecuteAsync();
        _workspace.Sessions.FailUpdates = true;

        await detail.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Same(detail, _navigator.Current);
        Assert.Equal("[StatusSaveFailed]", detail.Status);
        _workspace.Sessions.FailUpdates = false;
        await AssertUnchangedAsync(sessionId);
    }

    private async Task AssertUnchangedAsync(Guid sessionId)
    {
        WorkoutSession? stored = await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false);
        Assert.NotNull(stored);
        Assert.Equal(1, stored.Revision);
        Assert.Empty(await _workspace.Services.Sessions.ListTombstonesAsync(TestWorkspace.Cancel).ConfigureAwait(false));
    }

    private async Task<WorkoutDetailViewModel> OpenDetailAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        await Assert.IsType<HistoryViewModel>(_navigator.Current).Workouts[0].OpenCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }
}
