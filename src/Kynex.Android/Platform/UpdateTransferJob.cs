using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.App.Job;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// The user-initiated data transfer job of the update download. It runs the transfer that the user asked for: a manual
/// check, the freshness gate, then the download (UPD-001 step 5). When Android stops the job, the partial file stays
/// and the job runs again later. The Cancel action of the notification cancels only the download. A stop in the Task
/// Manager ends the process with no callback. The next app start then keeps the partial file and waits for a tap on
/// Download (<see cref="UpdateCenter.StartAsync"/>).
/// </summary>
[Service(Name = "dev.danielkindl.kynex.UpdateTransferJob", Permission = "android.permission.BIND_JOB_SERVICE", Exported = false)]
public sealed class UpdateTransferJob : JobService
{
    /// <summary>The job identifier of the download.</summary>
    internal const int JOB_ID = 2101;

    private static readonly TimeSpan s_notificationInterval = TimeSpan.FromSeconds(1);

    private CancellationTokenSource? _run;
    private long _lastNotification;

    /// <summary>Shows the job notification and starts the transfer.</summary>
    /// <param name="params">The job parameters.</param>
    /// <returns>True, because the transfer goes on in the background.</returns>
    public override bool OnStartJob(JobParameters? @params)
    {
        if (@params is null)
        {
            return false;
        }

        UpdateNotifier.CreateChannel(this);
        using (Notification notification = UpdateNotifier.BuildDownload(this, progress: null))
        {
            SetNotification(@params, UpdateNotifier.DOWNLOAD_ID, notification, JobEndNotificationPolicy.Remove);
        }

        UpdateHost.Log?.OnJobStarted();
        _ = RunAsync(@params);
        return true;
    }

    /// <summary>Stops the transfer. The partial file stays for the next run, apart from a stop by the user.</summary>
    /// <param name="params">The job parameters.</param>
    /// <returns>True when Android runs the job again later.</returns>
    public override bool OnStopJob(JobParameters? @params)
    {
        CancellationTokenSource? run = Volatile.Read(ref _run);
        try
        {
            run?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The transfer ended.
        }

        StopReason? reason = @params?.StopReason is int code ? (StopReason)code : null;
        UpdateHost.Log?.OnJobStopped(reason?.ToString() ?? "Unknown");
        if (reason == StopReason.User)
        {
            _ = Task.Run(UpdateHost.CancelAsync, CancellationToken.None);
            return false;
        }

        return true;
    }

    private async Task RunAsync(JobParameters parameters)
    {
        using CancellationTokenSource run = new();
        Volatile.Write(ref _run, run);
        try
        {
            UpdateCenter center = UpdateHost.Center ?? throw new InvalidOperationException("The updater is not available.");
            void OnChanged(object? sender, EventArgs e)
            {
                ShowProgress(parameters, center.Snapshot.Progress);
            }

            center.Changed += OnChanged;
            try
            {
                _ = await center.RunTransferAsync(run.Token).ConfigureAwait(false);
            }
            finally
            {
                center.Changed -= OnChanged;
            }
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested)
        {
            // Android stopped the job. OnStopJob decided about the next run.
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or Java.Lang.Exception)
        {
            UpdateHost.OnHostFailed("transfer", exception);
        }
        finally
        {
            if (!run.IsCancellationRequested)
            {
                JobFinished(parameters, wantsReschedule: false);
            }

            _ = Interlocked.CompareExchange(ref _run, value: null, comparand: run);
        }
    }

    private void ShowProgress(JobParameters parameters, DownloadProgress? progress)
    {
        long now = Environment.TickCount64;
        long last = Interlocked.Read(ref _lastNotification);
        if (progress is null || now - last < (long)s_notificationInterval.TotalMilliseconds || Interlocked.CompareExchange(ref _lastNotification, now, last) != last)
        {
            return;
        }

        using Notification notification = UpdateNotifier.BuildDownload(this, progress);
        SetNotification(parameters, UpdateNotifier.DOWNLOAD_ID, notification, JobEndNotificationPolicy.Remove);
    }
}
