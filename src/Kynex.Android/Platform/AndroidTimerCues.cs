using Android.Content;
using Android.Media;
using Android.OS;
using Android.Util;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// The alerts of the timers (R6, R24): a short vibration and a tick for each of the last three seconds, a long vibration and
/// a tone at the end. What a cue does comes from <see cref="TimerAlertPlan"/>: the setting Timer alerts, capped by the ringer
/// mode of the phone. The vibration needs the normal permission VIBRATE, which Android grants at install. Each cue goes to the
/// log under the tag KynexTimer, with the cue and what it did and no workout value. A failure of the platform never stops
/// the timer.
/// </summary>
/// <param name="context">The application context.</param>
/// <param name="preference">The setting Timer alerts, as the app holds it.</param>
internal sealed class AndroidTimerCues(Context context, TimerAlertPreference preference) : ITimerCues
{
    /// <summary>The log tag of the cues.</summary>
    public const string TAG = "KynexTimer";

    private const long TICK_VIBRATION_MILLISECONDS = 40;
    private const long END_VIBRATION_MILLISECONDS = 600;
    private const int TICK_TONE_MILLISECONDS = 60;
    private const int TICK_TONE_VOLUME = 80;

    private Ringtone? _endTone;
    private ToneGenerator? _tickTone;

    /// <summary>Gets the number of cues that the platform refused with an exception.</summary>
    public int Failures { get; private set; }

    /// <summary>Gets a value indicating whether the phone has a vibrator.</summary>
    public bool HasVibrator => Vibrator()?.HasVibrator == true;

    /// <inheritdoc/>
    public void LeadInTick(int secondsLeft)
    {
        Play("lead" + secondsLeft.ToString(System.Globalization.CultureInfo.InvariantCulture), end: false);
    }

    /// <inheritdoc/>
    public void CountdownTick(int secondsLeft)
    {
        Play("count" + secondsLeft.ToString(System.Globalization.CultureInfo.InvariantCulture), end: false);
    }

    /// <inheritdoc/>
    public void Finished()
    {
        Play("finished", end: true);
    }

    /// <inheritdoc/>
    public void RestFinished()
    {
        Play("rest", end: true);
    }

    private static string Thread()
    {
        return Looper.MyLooper() == Looper.MainLooper ? "main" : "other";
    }

    private void Play(string cue, bool end)
    {
        RingerState ringer = Ringer();
        TimerAlertPlan plan = TimerAlertPlan.For(preference.Mode, ringer);
        _ = Log.Debug(TAG, $"cue {cue} mode={preference.Mode} ringer={ringer} vibrate={plan.Vibrate} sound={plan.Sound} thread={Thread()}");
        try
        {
            if (plan.Vibrate)
            {
                Vibrate(end);
            }

            if (plan.Sound)
            {
                Sound(end);
            }
        }
        catch (Java.Lang.Exception exception)
        {
            // A cue that the platform refuses is lost. The timer and the save go on.
            Failures++;
            _ = Log.Warn(TAG, $"cue {cue} failed {exception.GetType().Name}");
        }
    }

    private RingerState Ringer()
    {
        AudioManager? audio = (AudioManager?)context.GetSystemService(Context.AudioService);
        return audio?.RingerMode switch
        {
            RingerMode.Vibrate => RingerState.Vibrate,
            RingerMode.Silent => RingerState.Silent,
            RingerMode.Normal => RingerState.Normal,
            _ => RingerState.Normal,
        };
    }

    private Vibrator? Vibrator()
    {
        return ((VibratorManager?)context.GetSystemService(Context.VibratorManagerService))?.DefaultVibrator;
    }

    private void Vibrate(bool end)
    {
        Vibrator? vibrator = Vibrator();
        if (vibrator?.HasVibrator != true)
        {
            return;
        }

        using VibrationEffect effect = VibrationEffect.CreateOneShot(end ? END_VIBRATION_MILLISECONDS : TICK_VIBRATION_MILLISECONDS, VibrationEffect.DefaultAmplitude)!;
        using VibrationAttributes attributes = VibrationAttributes.CreateForUsage((int)VibrationAttributesUsageType.Notification);
        vibrator.Vibrate(effect, attributes);
    }

    private void Sound(bool end)
    {
        if (end)
        {
            PlayEndTone();
            return;
        }

        _tickTone ??= new ToneGenerator(Stream.Notification, TICK_TONE_VOLUME);
        _ = _tickTone.StartTone(Tone.PropBeep, TICK_TONE_MILLISECONDS);
    }

    private void PlayEndTone()
    {
        if (_endTone is null)
        {
            global::Android.Net.Uri? uri = RingtoneManager.GetDefaultUri(RingtoneType.Notification);
            _endTone = uri is null ? null : RingtoneManager.GetRingtone(context, uri);
            if (_endTone is null)
            {
                return;
            }

            using AudioAttributes.Builder builder = new();
            using AudioAttributes? attributes = builder
                .SetUsage(AudioUsageKind.NotificationEvent)!
                .SetContentType(AudioContentType.Sonification)!
                .Build();
            _endTone.AudioAttributes = attributes;
        }

        _endTone.Play();
    }
}
