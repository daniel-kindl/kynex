using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// Issue #111: Home keeps the workout actions and opens the settings with a button at the top right. The settings group
/// the schedule, the sensor, Health Connect, backup and updates, with no unit choice, and meet the target rules at the narrowest
/// width, in landscape and with the largest font (AC-060).
/// </summary>
public sealed class SettingsViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new(updates: true);

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task HomeHasOnlyTheWorkoutActionsAndMeetsTheTargetRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HomeTitle"));
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSettings"));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("OpenSchedule")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("OpenSensors")));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Home-{width:F0}x{height:F0}-{textScale * 100:F0}"));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task SettingsHasEachEntryAndMeetsTheTargetRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            Assert.True(Assert.IsType<SettingsViewModel>(navigator.Current).HasBothDataEntries);
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Back")), window.FocusManager?.GetFocusedElement());
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsTitle"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSchedule"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSensors"));
            Assert.Empty(UiTree.All<RadioButton>(window));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenBackup"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenUpdates"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Settings-{width:F0}x{height:F0}-{textScale * 100:F0}"));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);
            _ = Assert.IsType<HomeViewModel>(navigator.Current);
        });
    }
}
