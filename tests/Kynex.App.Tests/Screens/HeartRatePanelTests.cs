using Kynex.App.Formatting;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>AC-017 and invariant 4: only a live value shows a number. Each other state names why and shows no number.</summary>
public sealed class HeartRatePanelTests : System.IAsyncDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    private readonly HeartRateCapture _capture;
    private readonly HeartRatePanel _panel;

    public HeartRatePanelTests()
    {
        ManualTimeProvider clock = new(TestWorkspace.T0);
        _capture = new HeartRateCapture(new FakeHeartRateSource(clock), new FakeHeartRateStore(), clock, new RecordingCaptureListener());
        _panel = new HeartRatePanel(new ValueFormatter(new FakeText(), System.Globalization.CultureInfo.GetCultureInfo("en-US")), _capture, new FakePermission());
    }

    public System.Threading.Tasks.ValueTask DisposeAsync()
    {
        return _capture.DisposeAsync();
    }

    [Fact]
    public void TheIdleCaptureShowsUnavailableAndThatKynexRecordsDuringAWorkout()
    {
        _panel.Refresh();

        Assert.Equal("[HeartRateUnavailable]", _panel.ValueText);
        Assert.Equal("[HeartRateIdle]", _panel.StatusText);
    }

    [Fact]
    public void ALiveValueShowsTheNumberAndTheSensor()
    {
        _panel.Show(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 128));

        Assert.Equal("128 bpm", _panel.ValueText);
        Assert.Equal("From Strap", _panel.StatusText);
        Assert.True(_panel.IsLive);
    }

    [Theory]
    [InlineData(HeartRateStatus.Idle, "[HeartRateIdle]")]
    [InlineData(HeartRateStatus.NoSensor, "[NoSensor]")]
    [InlineData(HeartRateStatus.PermissionDenied, "[HeartRatePermission]")]
    [InlineData(HeartRateStatus.BluetoothOff, "[HeartRateBluetoothOff]")]
    [InlineData(HeartRateStatus.Connecting, "Connecting to Strap")]
    [InlineData(HeartRateStatus.Connected, "Waiting for Strap")]
    [InlineData(HeartRateStatus.NoContact, "No contact on Strap")]
    [InlineData(HeartRateStatus.Stale, "No recent reading from Strap")]
    [InlineData(HeartRateStatus.Reconnecting, "Reconnecting to Strap")]
    public void EachOtherStateShowsUnavailableAndNamesWhy(HeartRateStatus status, string reason)
    {
        _panel.Show(new HeartRateCaptureState(status, s_strap, BeatsPerMinute: null));

        Assert.Equal("[HeartRateUnavailable]", _panel.ValueText);
        Assert.Equal(reason, _panel.StatusText);
        Assert.False(_panel.IsLive);
    }

    [Fact]
    public void AValueInAStateThatIsNotLiveIsNeverShown()
    {
        _panel.Show(new HeartRateCaptureState(HeartRateStatus.Stale, s_strap, 140));

        Assert.Equal("[HeartRateUnavailable]", _panel.ValueText);
        Assert.DoesNotContain("140", _panel.StatusText, System.StringComparison.Ordinal);
    }

    [Fact]
    public void ASensorWithNoNameIsNamedUnnamedSensor()
    {
        _panel.Show(new HeartRateCaptureState(HeartRateStatus.Live, new HeartRateSensor("11:22:33:44:55:66", string.Empty), 90));

        Assert.Equal("From [SensorUnnamed]", _panel.StatusText);
    }

    [Fact]
    public void OnlyAPermissionDenialOffersToAskAgain()
    {
        _panel.Show(new HeartRateCaptureState(HeartRateStatus.PermissionDenied, s_strap, BeatsPerMinute: null));
        Assert.True(_panel.IsPermissionDenied);

        _panel.Show(new HeartRateCaptureState(HeartRateStatus.BluetoothOff, s_strap, BeatsPerMinute: null));
        Assert.False(_panel.IsPermissionDenied);
    }
}
