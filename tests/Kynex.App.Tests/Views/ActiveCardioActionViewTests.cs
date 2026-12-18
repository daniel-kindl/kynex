using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>The cardio screen after Stop and in a landscape window: the primary action, the open values and the two panes.</summary>
public sealed class ActiveCardioActionViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task AfterStopTheValuesAreOpenAndTheActionIsFinishWorkoutOnTheLastActivity()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await CardioScreen.StartRunningAsync(_workspace, UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StopCardio"))).ConfigureAwait(true);

            Assert.False(UiTree.Has<ToggleButton>(window, active.Cardio.ValuesToggleName));
            _ = UiTree.Find<Button>(window, UiTree.Text("SaveCardio"));
            Button finish = UiTree.Find<Button>(window, UiTree.Text("Finish"));
            Assert.True(finish.Bounds.Height >= 56);
            _ = UiTree.Find<Button>(window, UiTree.Text("Pause"));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("StopCardio")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-cardio-stopped-320x640-100");
            UiTree.All<ScrollViewer>(window).First().ScrollToEnd();
            await UiTree.WaitAsync().ConfigureAwait(true);
            UiTree.Capture(window, "Active-cardio-stopped-values-320x640-100");

            await UiTree.ClickAsync(finish).ConfigureAwait(true);

            _ = Assert.IsType<Confirmation>(active.Confirmation);
        });
    }

    [Fact]
    public Task AfterStopWithAnActivityLeftTheActionNamesTheNextActivity()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await CardioScreen.StartRunningAsync(_workspace, UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await active.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StopCardio"))).ConfigureAwait(true);

            Button next = UiTree.Find<Button>(window, "Next: Bench press");
            Assert.True(next.Bounds.Height >= 56);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Finish")));
            Assert.Empty(TargetAudit.Run(window));

            await UiTree.ClickAsync(next).ConfigureAwait(true);

            Assert.Equal("Bench press", active.Selected!.Name);
            Assert.False(UiTree.Has<Button>(window, "Next: Bench press"));
        });
    }

    [Fact]
    public Task ALandscapeWindowHasTheHeaderOnTheFullWidthTheHeroTheTimeAndTheZoneBarOnTheLeftAndTheTrendAndTheValuesOnTheRight()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await CardioScreen.StartRunningAsync(_workspace, 914, UiTree.WIDE, 1).ConfigureAwait(true);
            await CardioScreen.ToggleAsync(UiTree.Find<ToggleButton>(window, active.Cardio.ValuesToggleName)).ConfigureAwait(true);

            Border header = UiTree.All<Border>(window).First(static border => border.Classes.Contains("status-line"));
            Assert.True(header.Bounds.Width >= window.Bounds.Width - 1, "The header does not span the full width.");
            TextBlock elapsed = UiTree.Find<TextBlock>(window, UiTree.Text("CardioElapsedLabel"));
            ZoneBar bar = Assert.Single(UiTree.All<ZoneBar>(window));
            HeartRateChart trend = Assert.Single(UiTree.All<HeartRateChart>(window));
            Button save = UiTree.Find<Button>(window, UiTree.Text("SaveCardio"));
            double half = window.Bounds.Width / 2;
            Assert.True(Left(elapsed, window) < half && Left(bar, window) + bar.Bounds.Width <= half + 1, "The time and the zone bar are not in the left pane.");
            Assert.True(Left(trend, window) >= half - 1 && Left(save, window) >= half - 1, "The trend and the values are not in the right pane.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-cardio-running-914x411-100");
        });
    }

    private static double Left(Control control, Visual root)
    {
        return control.TranslatePoint(default, root)!.Value.X;
    }
}
