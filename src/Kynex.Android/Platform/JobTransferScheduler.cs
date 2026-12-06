using System;
using Android.App.Job;
using Android.Content;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// Schedules the download as a user-initiated data transfer job (Android 14 and later). Only a tap in the visible app
/// schedules it. The job needs a network connection, and Android shows its notification and a stop action.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class JobTransferScheduler(Context context) : IUpdateTransferScheduler
{
    /// <inheritdoc/>
    public bool Schedule(long estimatedBytes)
    {
        JobScheduler scheduler = (JobScheduler)context.GetSystemService(Context.JobSchedulerService)!;
        using ComponentName component = new(context, Java.Lang.Class.FromType(typeof(UpdateTransferJob)));
        using JobInfo.Builder builder = new(UpdateTransferJob.JOB_ID, component);
        _ = builder.SetUserInitiated(userInitiated: true);
        _ = builder.SetRequiredNetworkType(NetworkType.Any);
        _ = builder.SetEstimatedNetworkBytes(estimatedBytes, 0);
        try
        {
            using JobInfo job = builder.Build() ?? throw new InvalidOperationException("Android did not build the job.");
            return scheduler.Schedule(job) == JobScheduler.ResultSuccess;
        }
        catch (Java.Lang.Exception)
        {
            // Android refuses the job, for example when the app is not visible. The screen tells the user to try again.
            return false;
        }
    }

    /// <inheritdoc/>
    public void Cancel()
    {
        JobScheduler scheduler = (JobScheduler)context.GetSystemService(Context.JobSchedulerService)!;
        scheduler.Cancel(UpdateTransferJob.JOB_ID);
    }
}
