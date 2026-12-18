using Android.Content;
using Android.Media;
using Android.OS;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Vibrates twice and plays the default notification sound at the end of a timer. Both follow the sound mode of the
/// phone: in vibrate mode only the vibration comes, in silent mode nothing. The vibration needs the normal permission
/// VIBRATE, which Android grants at install.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class AndroidTimerAlert(Context context) : ITimerAlert
{
    private static readonly long[] s_pattern = [0, 250, 150, 250];

    /// <inheritdoc/>
    public void Play()
    {
        Vibrate();
        PlaySound();
    }

    private void Vibrate()
    {
        VibratorManager? manager = (VibratorManager?)context.GetSystemService(Context.VibratorManagerService);
        Vibrator? vibrator = manager?.DefaultVibrator;
        if (vibrator?.HasVibrator != true)
        {
            return;
        }

        using VibrationEffect effect = VibrationEffect.CreateWaveform(s_pattern, repeat: -1)!;
        using VibrationAttributes attributes = VibrationAttributes.CreateForUsage((int)VibrationAttributesUsageType.Notification);
        vibrator.Vibrate(effect, attributes);
    }

    private void PlaySound()
    {
        AudioManager? audio = (AudioManager?)context.GetSystemService(Context.AudioService);
        if (audio?.RingerMode != RingerMode.Normal)
        {
            return;
        }

        global::Android.Net.Uri? uri = RingtoneManager.GetDefaultUri(RingtoneType.Notification);
        Ringtone? ringtone = uri is null ? null : RingtoneManager.GetRingtone(context, uri);
        if (ringtone is null)
        {
            return;
        }

        using AudioAttributes.Builder builder = new();
        using AudioAttributes? attributes = builder
            .SetUsage(AudioUsageKind.NotificationEvent)!
            .SetContentType(AudioContentType.Sonification)!
            .Build();
        ringtone.AudioAttributes = attributes;
        ringtone.Play();
    }
}
