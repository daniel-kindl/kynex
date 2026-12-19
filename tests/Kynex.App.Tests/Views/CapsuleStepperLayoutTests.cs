using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// The capsule stepper looks the same on each screen: the capsules of one screen have one width and end on one edge,
/// also when one of them goes under its label. It is 56 dp high in a workout and 48 dp high elsewhere.
/// </summary>
public sealed class CapsuleStepperLayoutTests : IDisposable
{
    private const double WORKOUT_HEIGHT = 56;
    private const double COMPACT_HEIGHT = 48;

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheSettingsCapsulesAreCompactAndAligned(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, textScale).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            AssertAligned(window, Height(COMPACT_HEIGHT, textScale), expected: 2);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheSetCardCapsulesAreWorkoutSizeAndAligned(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, textScale).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
            // The current set, then the open done set: each has a weight and a reps capsule. The rest strip is apart.
            Border[] current = [.. Capsules(window).Where(static capsule => !IsRest(capsule))];
            Assert.Equal(2, current.Length);
            AssertAligned(window, current, Height(WORKOUT_HEIGHT, textScale));
            double width = current[0].Bounds.Width;

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);

            Border[] open = [.. Capsules(window).Where(static capsule => !IsRest(capsule))];
            Assert.Equal(2, open.Length);
            AssertAligned(window, open, Height(WORKOUT_HEIGHT, textScale));
            Assert.True(Math.Abs(open[0].Bounds.Width - width) < 1, "The open set has other capsules than the current set.");
            UiTree.Capture(window, "Capsules-set-card-320-" + (textScale * 100).ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
        });
    }

    [Fact]
    public Task TheRestStripCapsuleIsWorkoutSize()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);

            Border rest = Assert.Single(Capsules(window), IsRest);
            AssertAligned(window, [rest], WORKOUT_HEIGHT);
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Capsules-rest-320-100");
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheRoutineEditorCapsulesAreCompactAndAligned(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Guid routineId = Guid.NewGuid();
            Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Train).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditRoutineName").Replace("{0}", "Legs", StringComparison.Ordinal))).ConfigureAwait(true);

            AssertAligned(window, Height(COMPACT_HEIGHT, textScale), expected: 2);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    private static void AssertAligned(Window window, double? height, int expected)
    {
        Border[] capsules = [.. Capsules(window)];
        Assert.Equal(expected, capsules.Length);
        AssertAligned(window, capsules, height);
    }

    private static void AssertAligned(Window window, Border[] capsules, double? height)
    {
        Rect[] boxes = [.. capsules.Select(capsule => Box(capsule, window))];
        Assert.All(boxes, box => Assert.True(Math.Abs(box.Width - boxes[0].Width) < 1, "The capsules have different widths."));
        Assert.All(boxes, box => Assert.True(Math.Abs(box.Right - boxes[0].Right) < 1, "The capsules do not end on one edge."));
        if (height is { } target)
        {
            // The target height of the steppers, plus the 1 dp outline above and below.
            Assert.All(boxes, box => Assert.True(Math.Abs(box.Height - target - 2) < 1, "A capsule is " + box.Height.ToString(System.Globalization.CultureInfo.InvariantCulture) + " dp high, not the target and its outline."));
        }
    }

    /// <summary>The height to check: at the largest text the value may make a capsule higher, so only the alignment counts.</summary>
    /// <param name="height">The target height of the steppers.</param>
    /// <param name="textScale">The text scale of the window.</param>
    /// <returns>The height, or null to check none.</returns>
    private static double? Height(double height, double textScale)
    {
        return textScale > 1 ? null : height;
    }

    private static Border[] Capsules(Window window)
    {
        return [.. UiTree.All<Border>(window).Where(static border => border.Classes.Contains("capsule"))];
    }

    private static bool IsRest(Border capsule)
    {
        return capsule.GetLogicalDescendants().OfType<Button>().Any(static button => button.Classes.Contains("rest"));
    }

    private static Rect Box(Control control, Visual root)
    {
        return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(root)!.Value);
    }
}
