using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R5, R8 (UI): the spinner of Complete set and the focus of an open done set.</summary>
public sealed class ActiveSetLogFocusViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TheSpinnerTurnsOnlyWhileTheStoreSaves()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _workspace.Sessions.UpdateGate = gate.Task;

            Task saving = active.CompleteSetCommand.ExecuteAsync();
            UiTree.Settle();
            Avalonia.Controls.Shapes.Path spinner = UiTree.All<Avalonia.Controls.Shapes.Path>(window).Single(static path => HasClass(path, "spinner"));
            Assert.True(HasClass(spinner, "saving"));
            double first = await AngleAsync(spinner).ConfigureAwait(true);
            await Task.Delay(150, TestContext.Current.CancellationToken).ConfigureAwait(true);
            double second = await AngleAsync(spinner).ConfigureAwait(true);
            Assert.NotEqual(first, second);

            gate.SetResult();
            await saving.ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.False(HasClass(spinner, "saving"));
            Assert.False(spinner.IsEffectivelyVisible);
            double stopped = await AngleAsync(spinner).ConfigureAwait(true);
            await Task.Delay(150, TestContext.Current.CancellationToken).ConfigureAwait(true);
            Assert.Equal(stopped, await AngleAsync(spinner).ConfigureAwait(true));
        });
    }

    [Fact]
    public Task AnOpenSetTakesTheFocusIntoItsEditorAndGivesItBackToItsRowOnCloseAndOnSave()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await CompleteAsync(window, active).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);
            Button inEditor = Assert.IsType<Button>(window.FocusManager?.GetFocusedElement());
            Assert.True(HasClass(inEditor, "stepper"));
            Assert.Same(active.Editor, inEditor.DataContext);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Cancel"))).ConfigureAwait(true);
            AssertRowFocused(window, active);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);
            active.Editor.WeightText = "105";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Save set 1")).ConfigureAwait(true);
            AssertRowFocused(window, active);
            Assert.Equal("105 kg × 5", active.Selected!.Sets[0].Values);
        });
    }

    [Fact]
    public Task TheCurrentSetInputsAndTheWarmUpToggleAreOffWhileASetSaves()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            ToggleButton warmUp = Assert.Single(UiTree.All<ToggleButton>(window));
            Assert.True(warmUp.IsEffectivelyEnabled);
            Assert.All(Inputs(window), static control => Assert.True(control.IsEffectivelyEnabled));
            TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _workspace.Sessions.UpdateGate = gate.Task;

            Task saving = active.CompleteSetCommand.ExecuteAsync();
            UiTree.Settle();

            Assert.False(warmUp.IsEffectivelyEnabled);
            Assert.NotEmpty(Inputs(window));
            Assert.All(Inputs(window), static control => Assert.False(control.IsEffectivelyEnabled));

            gate.SetResult();
            await saving.ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(UiTree.All<ToggleButton>(window).Single().IsEffectivelyEnabled);
            Assert.All(Inputs(window), static control => Assert.True(control.IsEffectivelyEnabled));
        });
    }

    [Fact]
    public Task TheInputsOfAnOpenSetAreOffWhileItSaves()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await CompleteAsync(window, active).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);
            active.Editor.WeightText = "105";
            Assert.All(Inputs(window), static control => Assert.True(control.IsEffectivelyEnabled));
            TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _workspace.Sessions.UpdateGate = gate.Task;

            Task saving = active.Selected!.Sets[0].SaveCommand!.ExecuteAsync();
            UiTree.Settle();

            Assert.NotEmpty(Inputs(window));
            Assert.All(Inputs(window), static control => Assert.False(control.IsEffectivelyEnabled));
            Assert.False(UiTree.Find<Button>(window, UiTree.Text("Cancel")).IsEffectivelyEnabled);

            gate.SetResult();
            await saving.ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.All(Inputs(window), static control => Assert.True(control.IsEffectivelyEnabled));
        });
    }

    private static Control[] Inputs(Window window)
    {
        return [.. UiTree.All<TextBox>(window), .. UiTree.All<Button>(window).Where(static button => HasClass(button, "stepper") && !HasClass(button, "small"))];
    }

    private static void AssertRowFocused(Window window, ActiveWorkoutViewModel active)
    {
        Button row = Assert.IsType<Button>(window.FocusManager?.GetFocusedElement());
        Assert.Equal(active.Selected!.Sets[0].SetId, Assert.IsType<SetItem>(row.DataContext).SetId);
        Assert.True(HasClass(row, "row"));
    }

    private static async Task<double> AngleAsync(Avalonia.Controls.Shapes.Path spinner)
    {
        await Task.Delay(30, TestContext.Current.CancellationToken).ConfigureAwait(true);
        UiTree.Settle();
        Avalonia.Media.RotateTransform turn = spinner.RenderTransform switch
        {
            Avalonia.Media.RotateTransform rotate => rotate,
            Avalonia.Media.TransformGroup group => group.Children.OfType<Avalonia.Media.RotateTransform>().Single(),
            _ => throw new Xunit.Sdk.XunitException("The spinner has no rotation."),
        };
        return turn.Angle;
    }

    private static bool HasClass(Control control, string name)
    {
        return control.Classes.Contains(name);
    }

    private static async Task CompleteAsync(Window window, ActiveWorkoutViewModel active)
    {
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> ShowWorkoutAsync(double width, double height, double textScale)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active);
    }
}
