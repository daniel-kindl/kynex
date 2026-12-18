using System;
using Android.Content;
using Android.OS;
using Android.Util;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Ticks the timers of the process while the screen is off (R16, R24). The Avalonia timer may stop with the activity, so the
/// recording service ticks <see cref="TimerPulse"/> itself. The tick runs on the main looper, the thread of the UI and of the
/// service callbacks, so the timers need no lock. A handler waits on uptime, which stops while the CPU sleeps, so a partial
/// wake lock is held while a timer needs a tick. It has a timeout, and each tick renews it, so a lost tick never holds the
/// CPU for long. Each tick that follows the first goes to the log under the tag KynexTimer.
/// </summary>
internal sealed class TimerTicker : Java.Lang.Object, Java.Lang.IRunnable
{
    private const long WAKE_LOCK_TIMEOUT_MILLISECONDS = 120_000;

    private readonly TimerPulse _pulse;
    private readonly Handler _handler = new(Looper.MainLooper!);
    private readonly PowerManager.WakeLock? _wakeLock;

    /// <summary>Initializes a new instance of the <see cref="TimerTicker"/> class.</summary>
    /// <param name="context">The context of the service.</param>
    /// <param name="pulse">The heartbeat of the timers.</param>
    public TimerTicker(Context context, TimerPulse pulse)
    {
        _pulse = pulse;
        PowerManager? power = (PowerManager?)context.GetSystemService(Context.PowerService);
        _wakeLock = power?.NewWakeLock(WakeLockFlags.Partial, "Kynex:timer");
        _wakeLock?.SetReferenceCounted(value: false);
    }

    /// <summary>Gets a value indicating whether the ticker waits for its next tick.</summary>
    public bool IsArmed { get; private set; }

    /// <summary>Starts the ticks when a timer needs them, or stops them when none does. It runs on the main looper.</summary>
    public void Arm()
    {
        _handler.RemoveCallbacks(this);
        if (_pulse.NextTickDelay is not { } delay)
        {
            Release();
            return;
        }

        _wakeLock?.Acquire(WAKE_LOCK_TIMEOUT_MILLISECONDS);
        if (!IsArmed)
        {
            _ = Log.Debug(AndroidTimerCues.TAG, $"ticker armed thread={(Looper.MyLooper() == Looper.MainLooper ? "main" : "other")}");
        }

        IsArmed = true;
        _ = _handler.PostDelayed(this, (long)Math.Ceiling(delay.TotalMilliseconds));
    }

    /// <summary>Stops the ticks and releases the wake lock.</summary>
    public void Stop()
    {
        _handler.RemoveCallbacks(this);
        Release();
    }

    /// <summary>Ticks the timers and waits for the next tick.</summary>
    public void Run()
    {
        _pulse.Tick();
        Arm();
    }

    private void Release()
    {
        if (IsArmed)
        {
            _ = Log.Debug(AndroidTimerCues.TAG, "ticker idle");
        }

        IsArmed = false;
        if (_wakeLock?.IsHeld == true)
        {
            _wakeLock.Release();
        }
    }

    /// <summary>Stops the ticks and frees the handler.</summary>
    /// <param name="disposing">True when called from Dispose.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Stop();
            _handler.Dispose();
        }

        base.Dispose(disposing);
    }
}
