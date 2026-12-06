using System;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Health.Connect;
using Android.OS;
using Android.Runtime;
using Kynex.Core.HealthSync;
using Class = Java.Lang.Class;

namespace Kynex.Android.Platform;

/// <summary>
/// Runs one call of the framework Health Connect API and gives its result or its failure category. A call never throws,
/// apart from <see cref="System.OperationCanceledException"/> when the token cancels it. No failure text leaves this class, so
/// no record ID or health value can reach a log.
/// </summary>
internal static class HealthConnectCall
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

    /// <summary>Gets the Health Connect manager of the framework.</summary>
    /// <param name="context">The context.</param>
    /// <returns>The manager, or null when the phone has no Health Connect.</returns>
    public static HealthConnectManager? Manager(Context context)
    {
        using Class managerType = Class.FromType(typeof(HealthConnectManager));
        return (HealthConnectManager?)context.GetSystemService(managerType);
    }

    /// <summary>Starts a call and waits for its outcome.</summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="call">Starts the call with the receiver of its outcome.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The result, or the failure with the error code of Health Connect.</returns>
    /// <exception cref="System.OperationCanceledException">The token canceled the wait.</exception>
    public static async Task<HealthCallResult<T>> RunAsync<T>(Action<IOutcomeReceiver> call, CancellationToken cancellationToken)
        where T : Java.Lang.Object
    {
        using Receiver<T> receiver = new();
        try
        {
            call(receiver);
            return await receiver.Outcome.Task.WaitAsync(s_timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return HealthCallResult<T>.Failed(HealthFailure.Transient, reason: null);
        }
        catch (Java.Lang.SecurityException)
        {
            return HealthCallResult<T>.Failed(HealthFailure.PermissionDenied, HealthConnectExceptionErrorReason.Security);
        }
        catch (Java.Lang.IllegalArgumentException)
        {
            return HealthCallResult<T>.Failed(HealthFailure.Rejected, HealthConnectExceptionErrorReason.InvalidArgument);
        }
        catch (Java.Lang.Exception)
        {
            return HealthCallResult<T>.Failed(HealthFailure.Transient, reason: null);
        }
    }

    /// <summary>Maps an error reason of Health Connect to a failure category.</summary>
    /// <param name="reason">The error reason, or null when Health Connect gave none.</param>
    /// <returns>The category.</returns>
    public static HealthFailure Classify(HealthConnectExceptionErrorReason? reason)
    {
        return reason switch
        {
            HealthConnectExceptionErrorReason.Security => HealthFailure.PermissionDenied,
            HealthConnectExceptionErrorReason.Remote => HealthFailure.Unavailable,
            HealthConnectExceptionErrorReason.RateLimitExceeded => HealthFailure.RateLimited,
            HealthConnectExceptionErrorReason.InvalidArgument or HealthConnectExceptionErrorReason.UnsupportedOperation => HealthFailure.Rejected,
            HealthConnectExceptionErrorReason.Unknown
                or HealthConnectExceptionErrorReason.Internal
                or HealthConnectExceptionErrorReason.Io
                or HealthConnectExceptionErrorReason.DataSyncInProgress
                or null => HealthFailure.Transient,
            _ => HealthFailure.Transient,
        };
    }

    private sealed class Receiver<T> : Java.Lang.Object, IOutcomeReceiver
        where T : Java.Lang.Object
    {
        public TaskCompletionSource<HealthCallResult<T>> Outcome { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnResult(Java.Lang.Object? result)
        {
            _ = Outcome.TrySetResult(result is null or T
                ? new HealthCallResult<T>(result as T, HealthFailure.None, Reason: null)
                : HealthCallResult<T>.Failed(HealthFailure.Transient, reason: null));
        }

        public void OnError(Java.Lang.Object error)
        {
            HealthConnectExceptionErrorReason? reason = error.JavaCast<HealthConnectException>()?.ErrorCode;
            _ = Outcome.TrySetResult(HealthCallResult<T>.Failed(Classify(reason), reason));
        }
    }
}
