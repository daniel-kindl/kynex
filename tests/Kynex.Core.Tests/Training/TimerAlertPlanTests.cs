using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>R6, R24: what a cue does for each setting and ringer mode. Silent mode gives nothing, as Android drops notification vibration then.</summary>
public sealed class TimerAlertPlanTests
{
    [Theory]
    [InlineData(TimerAlertMode.SoundAndVibration, RingerState.Normal, true, true)]
    [InlineData(TimerAlertMode.SoundAndVibration, RingerState.Vibrate, true, false)]
    [InlineData(TimerAlertMode.SoundAndVibration, RingerState.Silent, false, false)]
    [InlineData(TimerAlertMode.Vibration, RingerState.Normal, true, false)]
    [InlineData(TimerAlertMode.Vibration, RingerState.Vibrate, true, false)]
    [InlineData(TimerAlertMode.Vibration, RingerState.Silent, false, false)]
    [InlineData(TimerAlertMode.Off, RingerState.Normal, false, false)]
    [InlineData(TimerAlertMode.Off, RingerState.Vibrate, false, false)]
    [InlineData(TimerAlertMode.Off, RingerState.Silent, false, false)]
    public void TheSettingCapsWhatTheRingerModeAllows(TimerAlertMode mode, RingerState ringer, bool vibrate, bool sound)
    {
        TimerAlertPlan plan = TimerAlertPlan.For(mode, ringer);

        Assert.Equal(vibrate, plan.Vibrate);
        Assert.Equal(sound, plan.Sound);
    }

    [Fact]
    public void TheDefaultPreferenceIsSoundAndVibration()
    {
        Assert.Equal(TimerAlertMode.SoundAndVibration, new TimerAlertPreference().Mode);
    }
}
