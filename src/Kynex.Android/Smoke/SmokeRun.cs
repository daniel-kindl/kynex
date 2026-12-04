using System.Threading.Tasks;

namespace Kynex.Android.Smoke;

/// <summary>Connects the activity and the foreground service during one smoke run.</summary>
internal static class SmokeRun
{
    public const int NOTIFICATION_ID = 1001;
    public const string CHANNEL_ID = "workout_recording";

    public static TaskCompletionSource ServiceChecksCompleted { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static TaskCompletionSource ServiceDestroyed { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
