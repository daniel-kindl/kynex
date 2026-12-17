using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// Settings is the third tab of the bottom navigation. It groups Training, Data and About, has no unit choice, and meets
/// the target rules at the narrowest width, in landscape and with the largest font (AC-060).
/// </summary>
public sealed class SettingsViewTests : IDisposable
{
    private static readonly string[] s_rowKeys = ["OpenSensors", "OpenZones", "OpenBackup", "ExportDatabase"];

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TrainHasNoSettingsButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);

            _ = UiTree.Title(window, "TrainTitle");
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
            Assert.DoesNotContain(UiTree.All<Button>(window), static button => string.Equals(UiTree.NameOf(button), "Settings", StringComparison.Ordinal));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("OpenSensors")));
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

            Assert.True(Assert.IsType<SettingsViewModel>(navigator.Current).HasBackup);
            Assert.Equal(Tab.Settings, navigator.SelectedTab);
            _ = UiTree.Title(window, "SettingsTitle");
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsTrainingTitle"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsDataTitle"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSensors"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenZones"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenBackup"));
            _ = UiTree.Find<Button>(window, UiTree.Text("ExportDatabase"));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Back")));
            Assert.Empty(UiTree.All<RadioButton>(window));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Settings-{width:F0}x{height:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task EachSettingsRowHasItsOwnIcon()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            Geometry?[] icons = [.. s_rowKeys
                .Select(key => UiTree.All<Path>(UiTree.Find<Button>(window, UiTree.Text(key))).First().Data)];

            Assert.All(icons, icon => Assert.NotNull(icon));
            Assert.Equal(icons.Length, icons.Distinct(ReferenceEqualityComparer.Instance).Count());
        });
    }

    [Fact]
    public Task AboutShowsTheVersionOfTheApp()
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Version = "1.2.3";
            _workspace.Restart();
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsAboutTitle"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("AboutVersion").Replace("{0}", "1.2.3", StringComparison.Ordinal));
        });
    }

    [Fact]
    public Task BackFromASettingsScreenReturnsToTheSettingsTab()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenZones"))).ConfigureAwait(true);
            _ = Assert.IsType<HeartRateZonesViewModel>(navigator.Current);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);

            _ = Assert.IsType<SettingsViewModel>(navigator.Current);
            Assert.Equal(Tab.Settings, navigator.SelectedTab);
        });
    }
}
