using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R5 (UI): a changed weight or changed repetitions carry to the later sets. The gray planned rows follow the live input
/// at once, and the next set opens with the carried values. A starting value is never a recorded value.
/// </summary>
public sealed class ActiveCarryForwardTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AChangedWeightMovesThePlannedRowsAtOnceAndTheNextSetOpensWithIt()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        Assert.Equal(["100 kg × 5", "100 kg × 5"], Values(active));

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);

        Assert.Equal("102.5", active.Entry.WeightText);
        Assert.Equal(["102.5 kg × 5", "102.5 kg × 5"], Values(active));
        Assert.Equal(["Set 2, planned, 102.5 kg × 5", "Set 3, planned, 102.5 kg × 5"], active.PlannedSets.Select(static planned => planned.Name), StringComparer.Ordinal);
        Assert.Empty(Assert.Single((await SessionAsync(active)).Activities).Sets);

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Equal("Set 2", active.EntryTitle);
        Assert.Equal("102.5", active.Entry.WeightText);
        Assert.Equal("5", active.Entry.RepsText);
        Assert.Equal(["102.5 kg × 5"], Values(active));
        _ = Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets);
    }

    [Fact]
    public async Task ChangedRepsCarryToo()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);

        active.Entry.IncreaseRepsCommand.Execute(parameter: null);

        Assert.Equal(["100 kg × 6", "100 kg × 6"], Values(active));
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal("100", active.Entry.WeightText);
        Assert.Equal("6", active.Entry.RepsText);
    }

    [Fact]
    public async Task APyramidKeepsItsStepsAndAValueTypedBackToTheTargetCarriesTheTarget()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 110m, 120m);

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);
        active.Entry.IncreaseRepsCommand.Execute(parameter: null);

        Assert.Equal(["110 kg × 6", "120 kg × 6"], Values(active));
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal("110", active.Entry.WeightText);
        Assert.Equal("6", active.Entry.RepsText);
        Assert.Equal(["120 kg × 6"], Values(active));

        active.Entry.RepsText = "5";
        Assert.Equal(["120 kg × 5"], Values(active));
    }

    [Fact]
    public async Task ARevertedValueGivesTheTargetsBack()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        active.Entry.IncreaseWeightCommand.Execute(parameter: null);

        active.Entry.DecreaseWeightCommand.Execute(parameter: null);

        Assert.Equal(["100 kg × 5", "100 kg × 5"], Values(active));
    }

    [Fact]
    public async Task AWarmUpIsNeverTheReferenceNeitherLiveNorAfterTheSave()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        active.IsWarmup = true;
        active.Entry.WeightText = "60";
        active.Entry.RepsText = "10";

        Assert.Equal(["100 kg × 5", "100 kg × 5"], Values(active));
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Equal("100", active.Entry.WeightText);
        Assert.Equal("5", active.Entry.RepsText);
        Assert.Equal(["100 kg × 5"], Values(active));
    }

    [Fact]
    public async Task AnExtraSetBeyondTheTargetsStartsFromTheSetBefore()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m);
        await active.CompleteSetCommand.ExecuteAsync();
        active.Entry.WeightText = "105";
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Empty(active.PlannedSets);
        Assert.Equal("105", active.Entry.WeightText);

        active.Entry.WeightText = "110";
        Assert.Empty(active.PlannedSets);
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal("110", active.Entry.WeightText);
    }

    [Fact]
    public async Task WithoutTargetsTheNextSetStartsFromTheSetBefore()
    {
        ActiveWorkoutViewModel active = await StartAsync();
        active.Entry.WeightText = "80";
        active.Entry.RepsText = "8";

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Empty(active.PlannedSets);
        Assert.Equal("80", active.Entry.WeightText);
        Assert.Equal("8", active.Entry.RepsText);
    }

    [Fact]
    public async Task AnEditOfADoneSetLeavesTheDraftAndThePlannedRowsAlone()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        await active.CompleteSetCommand.ExecuteAsync();
        active.Entry.WeightText = "105";
        Assert.Equal(["105 kg × 5"], Values(active));

        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "110";
        await active.Selected.Sets[0].SaveCommand!.ExecuteAsync();

        Assert.Equal("105", active.Entry.WeightText);
        Assert.Equal("5", active.Entry.RepsText);
        Assert.Equal(["105 kg × 5"], Values(active));
        Assert.Equal(110m, Assert.Single((await SessionAsync(active)).Activities).Sets[0].Measurement.Weight!.Kilograms);
    }

    [Fact]
    public async Task AValueThatDiffersFromTheOfferedStartIsMarkedChangedUntilTheSave()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        Assert.False(active.Entry.WeightChanged);
        Assert.False(active.Entry.RepsChanged);
        Assert.Equal(string.Empty, active.Entry.WeightChange);

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);

        Assert.True(active.Entry.WeightChanged);
        Assert.False(active.Entry.RepsChanged);
        Assert.Equal("Changed from 100 kg", active.Entry.WeightChange);
        Assert.Equal(string.Empty, active.Entry.RepsChange);

        active.Entry.IncreaseRepsCommand.Execute(parameter: null);
        Assert.Equal("Changed from 5", active.Entry.RepsChange);

        active.Entry.DecreaseWeightCommand.Execute(parameter: null);
        Assert.False(active.Entry.WeightChanged);

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.False(active.Entry.WeightChanged);
        Assert.False(active.Entry.RepsChanged);
        Assert.Equal(string.Empty, active.Entry.WeightChange);
    }

    [Fact]
    public async Task TheEditorOfADoneSetNeverShowsChanged()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m);
        await active.CompleteSetCommand.ExecuteAsync();
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();

        active.Editor.WeightText = "110";

        Assert.False(active.Editor.WeightChanged);
        Assert.Equal(string.Empty, active.Editor.WeightChange);
    }

    [Fact]
    public async Task AnUntouchedOfferIsNotAReferenceSoTheLastSavedValueStillCarriesPastIt()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 110m, 100m);
        active.Entry.WeightText = "105";
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Equal("110", active.Entry.WeightText);
        Assert.Equal(["105 kg × 5"], Values(active));

        active.Entry.IncreaseRepsCommand.Execute(parameter: null);

        Assert.Equal(["105 kg × 6"], Values(active));
    }

    [Fact]
    public async Task OneUnreadableFieldKeepsTheOtherLiveFields()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        active.Entry.WeightText = "105";

        active.Entry.RepsText = string.Empty;

        Assert.Equal(["105 kg × 5", "105 kg × 5"], Values(active));

        active.Entry.WeightText = "heavy";
        active.Entry.RepsText = "6";

        Assert.Equal(["100 kg × 6", "100 kg × 6"], Values(active));
    }

    [Fact]
    public async Task DeletingASetOffersTheStartAgainWhenTheEntryIsUntouchedAndKeepsARealDraft()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 110m, 120m);
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal("110", active.Entry.WeightText);

        await DeleteFirstSetAsync(active);

        Assert.Equal("100", active.Entry.WeightText);
        Assert.False(active.Entry.WeightChanged);
        Assert.Equal(["110 kg × 5", "120 kg × 5"], Values(active));

        await active.CompleteSetCommand.ExecuteAsync();
        active.Entry.WeightText = "111";

        await DeleteFirstSetAsync(active);

        Assert.Equal("111", active.Entry.WeightText);
    }

    [Fact]
    public async Task ACorrectionOffersTheStartAgainWhenTheEntryIsUntouchedAndKeepsARealDraft()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(100m, 100m, 100m);
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal("100", active.Entry.WeightText);

        await CorrectFirstSetAsync(active, "105");

        Assert.Equal("105", active.Entry.WeightText);
        Assert.False(active.Entry.WeightChanged);
        Assert.Equal(["105 kg × 5"], Values(active));

        active.Entry.WeightText = "111";
        await CorrectFirstSetAsync(active, "106");

        Assert.Equal("111", active.Entry.WeightText);
    }

    [Fact]
    public async Task AnAddedLoadOnABodyweightTargetIsMarkedChangedAndCarries()
    {
        _ = await _workspace.FinishedBodyweightWorkoutAsync(3);
        ActiveWorkoutViewModel active = await StartAsync(TestWorkspace.PullUp);
        string[] before = Values(active);
        Assert.Equal(string.Empty, active.Entry.WeightText);
        Assert.False(active.Entry.WeightChanged);

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);

        Assert.True(active.Entry.WeightChanged);
        Assert.Equal("Changed from none", active.Entry.WeightChange);
        Assert.NotEqual(before, Values(active));
        Assert.Equal(2, Values(active).Length);
        Assert.Equal("2.5", active.Entry.WeightText);
    }

    private static async Task CorrectFirstSetAsync(ActiveWorkoutViewModel active, string weight)
    {
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync().ConfigureAwait(false);
        active.Editor.WeightText = weight;
        await active.Selected.Sets[0].SaveCommand!.ExecuteAsync().ConfigureAwait(false);
    }

    private static async Task DeleteFirstSetAsync(ActiveWorkoutViewModel active)
    {
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync().ConfigureAwait(false);
        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync().ConfigureAwait(false);
        await active.Confirmation!.ConfirmCommand.ExecuteAsync().ConfigureAwait(false);
    }

    private static string[] Values(ActiveWorkoutViewModel active)
    {
        return [.. active.PlannedSets.Select(static planned => planned.Values)];
    }

    private async Task<WorkoutSession> SessionAsync(ActiveWorkoutViewModel active)
    {
        return (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
    }

    private async Task<ActiveWorkoutViewModel> StartWithTargetsAsync(params decimal[] kilograms)
    {
        _ = await _workspace.FinishedWorkoutAsync(kilograms).ConfigureAwait(false);
        return await StartAsync().ConfigureAwait(false);
    }

    private async Task<ActiveWorkoutViewModel> StartAsync(Guid? exercise = null)
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(exercise ?? TestWorkspace.Squat).ConfigureAwait(false);
        await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(false);
        return active;
    }
}
