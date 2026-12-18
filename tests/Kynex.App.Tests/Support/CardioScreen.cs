using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Opens the active workout on a running cardio block with a live heart rate.</summary>
internal static class CardioScreen
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Polar H10 A1B2C3");

    /// <summary>Taps a row that opens and closes a part of the screen. The headless click runs only a command, so this sets the state that a tap sets.</summary>
    /// <param name="row">The row.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public static async Task ToggleAsync(Avalonia.Controls.Primitives.ToggleButton row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Assert.True(row.IsEffectivelyEnabled, "The row is disabled.");
        row.IsChecked = row.IsChecked != true;
        await UiTree.WaitAsync().ConfigureAwait(true);
    }

    /// <summary>Starts a free workout, adds indoor cycling, starts it and sends two minutes of readings.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="width">The window width.</param>
    /// <param name="height">The window height.</param>
    /// <param name="textScale">The text scale.</param>
    /// <returns>The window and the screen.</returns>
    public static async Task<(Window Window, ActiveWorkoutViewModel Active)> StartRunningAsync(TestWorkspace workspace, double width, double height, double textScale)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        await workspace.SaveMaximumAsync(190).ConfigureAwait(true);
        await workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddCardioAsync(CardioType.IndoorCycling).ConfigureAwait(true);
        await active.StartCardioCommand.ExecuteAsync().ConfigureAwait(true);
        await workspace.ConnectAsync().ConfigureAwait(true);
        for (int second = 0; second < 120; second += 2)
        {
            workspace.HeartRateSource.LastAttempt.Notify(0x06, (byte)(128 + (second / 5)));
            await workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
            active.Tick();
            workspace.Clock.Advance(TimeSpan.FromSeconds(2));
        }

        await UiTree.WaitAsync().ConfigureAwait(true);
        Assert.True(active.HeartRate.IsLive);
        return (window, active);
    }
}
