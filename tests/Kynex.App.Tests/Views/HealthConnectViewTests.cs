using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HealthSync;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-027, AC-033, AC-059 and AC-060 in a headless window: the Health Connect line on Home, the sessions of other apps in
/// History and the privacy screen meet the target rules, have names and fit at the narrowest width and the largest font.
/// </summary>
public sealed class HealthConnectViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 1)]
    [InlineData(UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 2)]
    public Task TheHealthConnectLineHasTextAnIconAndOneActionThatMeetTheTargetRules(double width, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            HealthConnectKit kit = new(_workspace);
            _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            kit.Platform.UpsertFailures.Enqueue(HealthFailure.Transient);
            _ = await kit.RunAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, textScale: textScale).ConfigureAwait(true);

            // Home shows the line only while the sync needs the user. Settings has the full state.
            Button retry = UiTree.Find<Button>(window, UiTree.Text("HealthRetryAction"));
            retry.BringIntoView();
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Home-HealthConnect-{width:F0}-{textScale * 100:F0}"));

            await UiTree.ClickAsync(retry).ConfigureAwait(true);
            await kit.Sync.WhenIdleAsync().ConfigureAwait(true);
            navigator.Current!.Tick();
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("HealthRetryAction")), "Retry still shows after a sync that succeeded.");

            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HealthConnectTitle"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HealthUpToDate"));
            _ = UiTree.Find<Button>(window, HealthConnectRow("HealthUpToDate"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Settings-HealthConnect-{width:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task SettingsHasNoHealthConnectOnAPhoneWithNoHealthConnect()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("HealthConnectTitle")));
            Assert.DoesNotContain(UiTree.All<Button>(window), static button => UiTree.NameOf(button)?.StartsWith(HealthConnectRowPrefix(), StringComparison.Ordinal) == true);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheSessionsOfOtherAppsAreTextWithTheirOriginAndFit(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            HealthConnectKit kit = new(_workspace);
            _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            kit.Platform.Write(FakeHealthPlatform.Session("com.example.runner", "r-1", TestWorkspace.T0.AddMinutes(10), TimeSpan.FromMinutes(30)) with { AppLabel = "Runner" });
            _ = await kit.RunAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            HistoryViewModel history = Assert.IsType<HistoryViewModel>(navigator.Current);
            ImportedHistoryItem imported = Assert.Single(history.Days().SelectMany(static day => day.Imported));
            _ = UiTree.Find<TextBlock>(window, "From Runner");
            _ = Assert.Single(UiTree.All<Border>(window), border => string.Equals(UiTree.NameOf(border), imported.AccessibleName, StringComparison.Ordinal));
            Assert.DoesNotContain(UiTree.All<Button>(window), static button => button.DataContext is ImportedHistoryItem);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"History-imported-{textScale * 100:F0}"));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task ThePrivacyScreenOpensFromSettingsTakesTheFocusAndBackReturns(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = new HealthConnectKit(_workspace);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, HealthConnectRow("HealthChecking"))).ConfigureAwait(true);

            _ = Assert.IsType<HealthPrivacyViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HealthPrivacyTitle"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HealthChecking"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HealthPrivacyRevoke"));
            Button back = UiTree.Find<Button>(window, UiTree.Text("Back"));
            Assert.Same(back, window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"HealthPrivacy-{textScale * 100:F0}"));

            await UiTree.ClickAsync(back).ConfigureAwait(true);
            _ = Assert.IsType<SettingsViewModel>(navigator.Current);
        });
    }

    private static string HealthConnectRow(string statusKey)
    {
        return string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(UiTree.Text("HealthConnectRowName")), UiTree.Text(statusKey));
    }

    private static string HealthConnectRowPrefix()
    {
        return HealthConnectRow("HealthChecking")[..^UiTree.Text("HealthChecking").Length];
    }
}
