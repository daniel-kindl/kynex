using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R-006 and UC-01 (`UI`): the routine editor adds a cardio activity of each kind from the picker. A cardio activity of a
/// routine has no targets and no rest, so the editor shows no inputs for it. It moves like a strength activity.
/// </summary>
public sealed class RoutineEditorCardioTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();
    private Guid _routineId;

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ACardioKindFromThePickerBecomesTheLastActivityWithNoTargetsOrRest()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();

        await editor.OpenPickerCommand.ExecuteAsync();
        Assert.True(editor.Picker.HasCardioChoices);
        Assert.Equal(Enum.GetValues<CardioType>().Length, editor.Picker.CardioChoices.Count);
        await editor.Picker.CardioChoices.Single(static choice => string.Equals(choice.Name, "[CardioRunning]", StringComparison.Ordinal)).PickCommand.ExecuteAsync();

        Assert.False(editor.IsPickerOpen);
        Assert.Equal(["Back squat", "[CardioRunning]"], editor.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        Assert.Equal("[FormCardio]", editor.Activities[1].Detail);
        Assert.Same(editor.Activities[1], editor.Selected);
        Assert.False(editor.IsStrengthSelected);
        Assert.False(editor.SaveTargetCommand.CanExecute(parameter: null));
        Assert.False(editor.SaveRestCommand.CanExecute(parameter: null));
        Assert.False(editor.UseDefaultRestCommand.CanExecute(parameter: null));
        _workspace.Restart();
        RoutineActivity cardio = (await FindAsync()).Activities[1];
        Assert.Equal(CardioType.Running, cardio.CardioType);
        Assert.Empty(cardio.Targets);
    }

    [Fact]
    public async Task ACardioActivityMovesAndAStrengthActivityShowsItsTargetsAgain()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        await editor.OpenPickerCommand.ExecuteAsync();
        await editor.Picker.CardioChoices[0].PickCommand.ExecuteAsync();

        await editor.Activities[1].MoveUpCommand.ExecuteAsync();
        await editor.Activities[1].SelectCommand.ExecuteAsync();

        Assert.True((await FindAsync()).Activities[0].IsCardio);
        Assert.Equal("Back squat", editor.Selected?.Name);
        Assert.True(editor.IsStrengthSelected);
        Assert.True(editor.SaveTargetCommand.CanExecute(parameter: null));
    }

    private async Task<RoutineEditorViewModel> OpenEditorAsync()
    {
        _routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(_routineId, "Legs", TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(_routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowRoutineEditorAsync(_routineId).ConfigureAwait(false);
        return Assert.IsType<RoutineEditorViewModel>(_navigator.Current);
    }

    private async Task<Routine> FindAsync()
    {
        Routine? routine = await _workspace.Services.Routines.FindAsync(_routineId, TestWorkspace.Cancel).ConfigureAwait(false);
        return Assert.IsType<Routine>(routine);
    }
}
