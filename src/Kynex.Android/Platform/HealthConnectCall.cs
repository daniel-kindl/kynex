using System;
using System.Collections.Generic;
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
/// Runs one call of the framework Health Connect API and gives its result or its failure category. Each Java exception
/// of the platform, also one that the call throws at once, becomes a failure category. So a call throws only
/// <see cref="System.OperationCanceledException"/> when the token cancels it, or the exception of a fault in the Kynex
/// code of the call. No failure text leaves this class, so no record ID or health value can reach a log.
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

    /// <summary>
    /// Starts a call and waits for its outcome. The wait ends after 20 seconds or when the token cancels it, but Health
    /// Connect keeps the receiver and can still answer later. So the receiver stays alive until the answer comes, and it
    /// releases itself then. A late answer only completes a task that nothing waits for.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="call">Starts the call with the receiver of its outcome.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The result, or the failure with the error code of Health Connect.</returns>
    /// <exception cref="System.OperationCanceledException">The token canceled the wait.</exception>
    public static async Task<HealthCallResult<T>> RunAsync<T>(Action<IOutcomeReceiver> call, CancellationToken cancellationToken)
        where T : Java.Lang.Object
    {
        try
        {
            Task<ReceivedOutcome> outcome = Receiver.Start(call);
            ReceivedOutcome received = await outcome.WaitAsync(s_timeout, cancellationToken).ConfigureAwait(false);
            return received switch
            {
                { Error: true } => HealthCallResult<T>.Failed(Classify(received.Reason), received.Reason),
                { Result: null } => new HealthCallResult<T>(Value: null, HealthFailure.None, Reason: null),
                { Result: T value } => new HealthCallResult<T>(value, HealthFailure.None, Reason: null),
                _ => HealthCallResult<T>.Failed(HealthFailure.Transient, reason: null),
            };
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

    /// <summary>The answer of Health Connect to one call.</summary>
    /// <param name="Result">The result, or null.</param>
    /// <param name="Error">True when Health Connect answered with an error.</param>
    /// <param name="Reason">The error reason of Health Connect, or null.</param>
    private sealed record ReceivedOutcome(Java.Lang.Object? Result, bool Error, HealthConnectExceptionErrorReason? Reason);

    /// <summary>
    /// Receives the answer of one call. Health Connect keeps the receiver until it answers, also after the wait ended, so
    /// Kynex keeps it in a list of waiting receivers and releases it only after the answer. It is not generic and it has
    /// the activation constructor, so Android can also make a new managed peer for an answer. Such a peer completes its
    /// own task, which nothing waits for.
    /// </summary>
    private sealed class Receiver : Java.Lang.Object, IOutcomeReceiver
    {
        private static readonly Lock s_gate = new();
        private static readonly HashSet<Receiver> s_waiting = [with(ReferenceEqualityComparer.Instance)];

        /// <summary>Initializes a new instance of the <see cref="Receiver"/> class for an answer that Kynex did not wait for.</summary>
        /// <param name="handle">The handle of the Java object.</param>
        /// <param name="transfer">The ownership of the handle.</param>
        public Receiver(IntPtr handle, JniHandleOwnership transfer)
            : base(handle, transfer)
        {
        }

        private Receiver()
        {
        }

        private TaskCompletionSource<ReceivedOutcome> Outcome { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Starts a call with a new receiver. The receiver stays in the list of waiting receivers until Health Connect
        /// answers. A call that throws, with a Java or a managed exception, releases the receiver at once.
        /// </summary>
        /// <param name="call">Starts the call.</param>
        /// <returns>The task of the answer.</returns>
        /// <exception cref="Java.Lang.Exception">The call failed before Health Connect took the receiver.</exception>
        public static Task<ReceivedOutcome> Start(Action<IOutcomeReceiver> call)
        {
            Receiver receiver = new();
            lock (s_gate)
            {
                _ = s_waiting.Add(receiver);
            }

            try
            {
                call(receiver);
            }
            catch
            {
                receiver.Release();
                throw;
            }

            return receiver.Outcome.Task;
        }

        public void OnResult(Java.Lang.Object? result)
        {
            _ = Outcome.TrySetResult(new ReceivedOutcome(result, Error: false, Reason: null));
            Release();
        }

        public void OnError(Java.Lang.Object error)
        {
            HealthConnectExceptionErrorReason? reason = error.JavaCast<HealthConnectException>()?.ErrorCode;
            _ = Outcome.TrySetResult(new ReceivedOutcome(Result: null, Error: true, reason));
            Release();
        }

        /// <summary>Takes the receiver out of the list and releases its Java reference. A receiver that is not in the list stays.</summary>
        private void Release()
        {
            lock (s_gate)
            {
                if (!s_waiting.Remove(this))
                {
                    return;
                }
            }

            Dispose();
        }
    }
}
