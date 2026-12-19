using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// The set cards keep each label on the row of its stepper, and an open done set has Delete in its header and Cancel
/// and Save on one row, at each supported width and text scale.
/// </summary>
public sealed class SetCardLayoutTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 640, 1)]
    public Task TheCurrentSetHasEachLabelOnTheRowOfItsStepper(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(width, height, textScale).ConfigureAwait(true);

            AssertOneRow(window, UiTree.Find<TextBlock>(window, "Weight (kg)"), UiTree.Find<Button>(window, UiTree.Text("DecreaseWeight")), UiTree.Find<TextBox>(window, "Weight (kg)"), UiTree.Find<Button>(window, UiTree.Text("IncreaseWeight")));
            AssertOneRow(window, UiTree.Find<TextBlock>(window, UiTree.Text("LabelReps")), UiTree.Find<Button>(window, UiTree.Text("DecreaseReps")), UiTree.Find<TextBox>(window, UiTree.Text("LabelReps")), UiTree.Find<Button>(window, UiTree.Text("IncreaseReps")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(UiTree.WIDE, 640, 1)]
    public Task AnOpenSetHasDeleteInItsHeaderAndCancelAndSaveOnOneRow(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(width, height, textScale).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);

            Button header = UiTree.Find<Button>(window, "Close Set 1");
            Button delete = UiTree.Find<Button>(window, "Delete Set 1");
            Button cancel = UiTree.Find<Button>(window, UiTree.Text("Cancel"));
            Button save = UiTree.Find<Button>(window, "Save set 1");
            Rect headerBox = Box(header, window);
            Rect deleteBox = Box(delete, window);
            Rect firstStepper = Box(UiTree.Find<Button>(window, UiTree.Text("DecreaseWeight")), window);

            Assert.True(deleteBox.Bottom <= firstStepper.Top, "Delete is not above the steppers.");
            Assert.True(deleteBox.Left >= headerBox.Right - 0.5, "Delete is not on the right of the header.");
            Assert.True(Math.Abs(Box(cancel, window).Center.Y - Box(save, window).Center.Y) < 1, "Cancel and Save are not on one row.");
            Assert.True(Math.Abs(Box(save, window).Right - deleteBox.Right) < 1 && Box(save, window).Left - Box(cancel, window).Right < 16, "Save does not fill the row after Cancel.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    private static void AssertOneRow(Window window, TextBlock label, params Control[] controls)
    {
        Rect labelBox = Box(label, window);
        foreach (Control control in controls)
        {
            Rect box = Box(control, window);
            Assert.True(labelBox.Center.Y >= box.Top && labelBox.Center.Y <= box.Bottom, "The label is not on the row of its stepper.");
            Assert.True(box.Left >= labelBox.Right - 0.5, "A stepper part is not right of its label.");
        }
    }

    private static Rect Box(Control control, Visual root)
    {
        return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(root)!.Value);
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
