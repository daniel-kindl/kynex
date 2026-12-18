using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// R15 in a headless window: the heart rate states of the active workout and the sensor screen
/// meet the target rules, have names, show a number only when live, and fit with the largest font.
/// </summary>
public sealed class HeartRateViewTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Polar H10 A1B2C3");
    private static readonly HeartRateSensor s_watch = new("11:22:33:44:55:66", string.Empty);

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData("live")]
    [InlineData("waiting")]
    [InlineData("stale")]
    [InlineData("reconnecting")]
    [InlineData("permission")]
    [InlineData("bluetooth-off")]
    [InlineData("no-sensor")]
    public Task TheStrengthHeartRateShowsANumberOnlyWhenLiveAndMeetsTheTargetRules(string state)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowStrengthAsync(state, UiTree.NARROW, textScale: 1).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("OpenSensors")));
            Assert.Equal(string.Equals(state, "permission", StringComparison.Ordinal), UiTree.Has<Button>(window, UiTree.Text("SensorsAllow")));
            bool live = string.Equals(state, "live", StringComparison.Ordinal);
            if (string.Equals(state, "no-sensor", StringComparison.Ordinal))
            {
                // With no sensor the heart rate is one short word in the header, and the strip is hidden (R15).
                _ = UiTree.Find<TextBlock>(window, UiTree.Text("HeartRateNoSensor"));
                Assert.False(UiTree.Has<TextBlock>(window, active.HeartRate.ValueText));
                Assert.False(UiTree.All<ZoneBar>(window).Any());
                Assert.False(UiTree.Has<TextBlock>(window, active.HeartRate.StatusText));
            }
            else
            {
                // The header shows the value with its unit, or a dash with the warning icon. The strip says why (R15).
                Assert.Equal(live, UiTree.Has<TextBlock>(window, active.HeartRate.ValueText));
                Assert.Equal(!live, UiTree.All<TextBlock>(window).Any(static block => string.Equals(block.Text, UiTree.Text("HeartRateNone"), StringComparison.Ordinal)));
                Assert.Equal(!live, UiTree.Has<TextBlock>(window, active.HeartRate.StatusText));
                Assert.False(UiTree.All<ZoneBar>(window).Any());
                Assert.Equal(!live, UiTree.HasIcon(window, "IconAlert"));
            }

            UiTree.Capture(window, "Strength-HeartRate-" + state);
        });
    }

    [Theory]
    [InlineData("live")]
    [InlineData("stale")]
    public Task TheStrengthHeartRateFitsWithTheLargestFont(string state)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowStrengthAsync(state, UiTree.NARROW, textScale: 2).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Strength-HeartRate-" + state + "-200");
        });
    }

    [Theory]
    [InlineData("live")]
    [InlineData("reconnecting")]
    public Task TheCardioHeartRateShowsANumberOnlyWhenLive(string state)
    {
        return Ui.RunAsync(async () =>
        {
            await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddCardioAsync(Core.Training.CardioType.IndoorCycling).ConfigureAwait(true);
            await DriveAsync(state).ConfigureAwait(true);
            active.Tick();
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            TextBlock[] values = [.. UiTree.All<TextBlock>(window).Where(block => string.Equals(block.Text, active.HeartRate.ValueText, StringComparison.Ordinal))];
            Assert.NotEmpty(values);
            Assert.All(values, value => Assert.Equal(string.Equals(state, "live", StringComparison.Ordinal), value.Text!.Any(char.IsDigit)));
            UiTree.Capture(window, "Cardio-HeartRate-" + state);
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheSensorScreenMeetsTheTargetRulesAndFits(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(true);
            _workspace.HeartRateSource.Advertisers.AddRange([s_strap, s_watch]);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenSensors"))).ConfigureAwait(true);
            SensorsViewModel sensors = Assert.IsType<SensorsViewModel>(navigator.Current);
            await sensors.SearchCompletion.ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<Button>(window, "Use Polar H10 A1B2C3");
            _ = UiTree.Find<Button>(window, "Use " + UiTree.Text("SensorUnnamed"));
            _ = UiTree.Find<Button>(window, UiTree.Text("SensorsForget"));
            _ = UiTree.Find<Button>(window, UiTree.Text("Back"));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("SensorsAllow")));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Sensors-{width:F0}x{height:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task TheSensorScreenWithThePermissionDeniedOffersAllowBluetooth()
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.HeartRateSource.Availability = HeartRateAvailability.PermissionDenied;
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenSensors"))).ConfigureAwait(true);
            _ = Assert.IsType<SensorsViewModel>(navigator.Current);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            _ = UiTree.Find<Button>(window, UiTree.Text("SensorsAllow"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("SensorsNoneFound")));
            UiTree.Capture(window, "Sensors-permission");
        });
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> ShowStrengthAsync(string state, double width, double textScale)
    {
        if (!string.Equals(state, "no-sensor", StringComparison.Ordinal))
        {
            await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(true);
        }

        _workspace.HeartRateSource.Availability = state switch
        {
            "permission" => HeartRateAvailability.PermissionDenied,
            "bluetooth-off" => HeartRateAvailability.BluetoothOff,
            _ => HeartRateAvailability.Available,
        };
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, 640, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await DriveAsync(state).ConfigureAwait(true);
        active.Tick();
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active);
    }

    private async Task DriveAsync(string state)
    {
        if (new[] { "permission", "bluetooth-off", "no-sensor" }.Contains(state, StringComparer.Ordinal))
        {
            return;
        }

        await _workspace.ConnectAsync().ConfigureAwait(true);
        if (string.Equals(state, "waiting", StringComparison.Ordinal))
        {
            await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
            return;
        }

        _workspace.HeartRateSource.LastAttempt.Notify(0x06, 132);
        await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        if (string.Equals(state, "stale", StringComparison.Ordinal))
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(6));
            await _workspace.Services.HeartRate.TickAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        }
        else if (string.Equals(state, "reconnecting", StringComparison.Ordinal))
        {
            _workspace.HeartRateSource.LastAttempt.Disconnect();
            await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        }
    }
}
