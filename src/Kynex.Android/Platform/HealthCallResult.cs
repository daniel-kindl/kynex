using Android.Health.Connect;
using Kynex.Core.HealthSync;

namespace Kynex.Android.Platform;

/// <summary>The outcome of one Health Connect call.</summary>
/// <typeparam name="T">The type of the result.</typeparam>
/// <param name="Value">The result, or null after a failure or for a call with no result.</param>
/// <param name="Failure">The failure category, or <see cref="HealthFailure.None"/>.</param>
/// <param name="Reason">The error reason of Health Connect, or null.</param>
internal sealed record HealthCallResult<T>(T? Value, HealthFailure Failure, HealthConnectExceptionErrorReason? Reason)
    where T : Java.Lang.Object
{
    /// <summary>Makes the outcome of a failed call.</summary>
    /// <param name="failure">The failure category.</param>
    /// <param name="reason">The error reason of Health Connect, or null.</param>
    /// <returns>The outcome.</returns>
    public static HealthCallResult<T> Failed(HealthFailure failure, HealthConnectExceptionErrorReason? reason)
    {
        return new HealthCallResult<T>(Value: null, failure, reason);
    }
}
