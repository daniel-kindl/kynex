using System.Threading.Tasks;

namespace Kynex.Android.Smoke;

/// <summary>Connects the activity and the foreground service during one smoke run.</summary>
internal static class SmokeRun
{
    /// <summary>The ID of the foreground notification.</summary>
    public const int NOTIFICATION_ID = 1001;

    /// <summary>The ID of the notification channel.</summary>
    public const string CHANNEL_ID = "workout_recording";

    /// <summary>Completes when the service finished its notification and BLE checks.</summary>
    public static TaskCompletionSource ServiceChecksCompleted { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the service is destroyed.</summary>
    public static TaskCompletionSource ServiceDestroyed { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
