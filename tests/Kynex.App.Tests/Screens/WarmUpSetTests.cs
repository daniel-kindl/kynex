using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R4 (UI): the active workout records a warm-up set when the warm-up toggle is on. The toggle turns off after each
/// set. The set lists and the detail mark a warm-up set, and a correction keeps the mark.
/// </summary>
public sealed class WarmUpSetTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AWarmUpSetIsStoredAsAWarmUpAndTheToggleTurnsOffAfterIt()
    {
        ActiveWorkoutViewModel active = await StartWithSquatAsync();

        await RecordAsync(active, "60", isWarmup: true);
        Assert.False(active.IsWarmup);
        await RecordAsync(active, "100", isWarmup: false);

        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!;
        Assert.Equal([true, false], Assert.Single(session.Activities).Sets.Select(static set => set.IsWarmup));
        Assert.Equal(["Set 1, warm-up", "Set 2"], active.Selected!.Sets.Select(static set => set.Number), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ACorrectionKeepsTheWarmUpMark()
    {
        ActiveWorkoutViewModel active = await StartWithSquatAsync();
        await RecordAsync(active, "60", isWarmup: true);

        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        Assert.True(active.HasOpenSet);
        active.Editor.WeightText = "65";
        await active.Selected.Sets[0].SaveCommand!.ExecuteAsync();

        WorkingSet set = Assert.Single(Assert.Single((await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!.Activities).Sets);
        Assert.True(set.IsWarmup);
        Assert.Equal("65 kg × 5", active.Selected!.Sets[0].Values);
    }

    [Fact]
    public async Task TheDetailMarksAWarmUpSet()
    {
        ActiveWorkoutViewModel active = await StartWithSquatAsync();
        await RecordAsync(active, "60", isWarmup: true);
        await RecordAsync(active, "100", isWarmup: false);

        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        WorkoutDetailViewModel summary = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal(["Set 1, warm-up", "Set 2"], Assert.Single(summary.Activities).Lines.Select(static line => line.Label), StringComparer.Ordinal);
    }

    private static async Task RecordAsync(ActiveWorkoutViewModel active, string weight, bool isWarmup)
    {
        active.Entry.WeightText = weight;
        active.Entry.RepsText = "5";
        active.IsWarmup = isWarmup;
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(false);
        Assert.Null(active.Status);
    }

    private async Task<ActiveWorkoutViewModel> StartWithSquatAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(_navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(false);
        return active;
    }
}
