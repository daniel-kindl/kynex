using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-013 (`UI`): Delete on the detail asks a named question with a danger action. Cancel and Android back change
/// nothing. Confirm deletes the workout, keeps a tombstone and shows History without it.
/// </summary>
public sealed class WorkoutDeletionScreenTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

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
        await FinishedWorkoutWithHeartRateAsync();
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        string[] before = StoreFile.ReadRows(_workspace.StorePath);
        await detail.DeleteCommand.ExecuteAsync();

        await detail.Confirmation!.CancelCommand.ExecuteAsync();

        Assert.Null(detail.Confirmation);
        Assert.Same(detail, _navigator.Current);
        Assert.Equal(before, StoreFile.ReadRows(_workspace.StorePath));
    }

    [Fact]
    public async Task AndroidBackClosesTheQuestionAndChangesNothing()
    {
        await FinishedWorkoutWithHeartRateAsync();
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        string[] before = StoreFile.ReadRows(_workspace.StorePath);
        await detail.DeleteCommand.ExecuteAsync();

        Assert.True(await _navigator.GoBackAsync());

        Assert.Null(detail.Confirmation);
        Assert.Same(detail, _navigator.Current);
        Assert.Equal(before, StoreFile.ReadRows(_workspace.StorePath));
    }

    [Fact]
    public async Task TheStoreComparisonSeesTheRowsOfTheWorkoutAndItsLedger()
    {
        await FinishedWorkoutWithHeartRateAsync();
        string[] rows = StoreFile.ReadRows(_workspace.StorePath);

        Assert.Contains(rows, static row => row.StartsWith("workout_session: ", StringComparison.Ordinal));
        Assert.Contains(rows, static row => row.StartsWith("working_set: ", StringComparison.Ordinal));
        Assert.Equal(
            "connected,sample,stopped",
            string.Join(',', rows.Where(static row => row.StartsWith("heart_rate_entry: ", StringComparison.Ordinal)).Select(static row => row.Split(" | ")[2])));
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
        Assert.Equal([kept], history.Workouts().Select(static item => item.SessionId));
        Assert.Null(history.FocusTarget);
        Assert.Null(await _workspace.Services.Sessions.FindAsync(deleted, TestWorkspace.Cancel));
        string tombstone = Assert.Single(StoreFile.ReadRows(_workspace.StorePath), static row => row.StartsWith("workout_tombstone: ", StringComparison.Ordinal));
        Assert.StartsWith("workout_tombstone: " + deleted + " | 2 | ", tombstone, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailedDeletionShowsAStatusAndKeepsTheWorkout()
    {
        await FinishedWorkoutWithHeartRateAsync();
        WorkoutDetailViewModel detail = await OpenDetailAsync();
        string[] before = StoreFile.ReadRows(_workspace.StorePath);
        await detail.DeleteCommand.ExecuteAsync();
        _workspace.Sessions.FailUpdates = true;

        await detail.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Same(detail, _navigator.Current);
        Assert.Equal("[StatusSaveFailed]", detail.Status);
        Assert.Equal(before, StoreFile.ReadRows(_workspace.StorePath));
    }

    /// <summary>
    /// Records a finished workout with one set and a ledger with a connected entry, a sample and the stop entry that
    /// the capture writes.
    /// </summary>
    /// <returns>A task that completes when the workout is finished and the capture wrote its stop entry.</returns>
    private async Task FinishedWorkoutWithHeartRateAsync()
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        await _workspace.HeartRateStore.AppendAsync(sessionId, HeartRateEntry.Event(HeartRateEntryKind.Connected, s_strap, Receipt()), TestWorkspace.Cancel).ConfigureAwait(false);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        await _workspace.HeartRateStore.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, 120, SensorContact.Detected, Receipt()), TestWorkspace.Cancel).ConfigureAwait(false);
        Assert.True(Weight.TryFromKilograms(100m, out Weight? weight));
        Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? measurement));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
    }

    private HeartRateReceipt Receipt()
    {
        return new HeartRateReceipt(_workspace.Clock.GetUtcNow(), TimeSpan.FromTicks(_workspace.Clock.GetTimestamp()));
    }

    private async Task<WorkoutDetailViewModel> OpenDetailAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        await Assert.IsType<HistoryViewModel>(_navigator.Current).Workouts()[0].OpenCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }
}
