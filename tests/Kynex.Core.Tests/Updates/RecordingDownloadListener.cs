using System.Collections.Generic;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class RecordingDownloadListener : IUpdateDownloadListener
{
    public List<DownloadRetry> Retries { get; } = [];

    public List<(string Tag, DownloadRestart Reason)> Restarts { get; } = [];

    public List<(string Tag, DownloadResult Result)> Finished { get; } = [];

    public List<(string? Tag, DownloadFailure Reason)> Refused { get; } = [];

    public List<(string? Tag, CleanupReason Reason)> CleanedUp { get; } = [];

    public List<(string? Tag, TransferRecovery Recovery)> Recovered { get; } = [];

    public List<(string? Tag, InstallFailure Reason)> InstallFailed { get; } = [];

    public List<string> HandedOff { get; } = [];

    public void OnInstallFailed(string? tag, InstallFailure reason)
    {
        InstallFailed.Add((tag, reason));
    }

    public void OnInstallHandedOff(string tag)
    {
        HandedOff.Add(tag);
    }

    public void OnRecovered(string? tag, TransferRecovery recovery)
    {
        Recovered.Add((tag, recovery));
    }

    public void OnRetry(DownloadRetry retry)
    {
        Retries.Add(retry);
    }

    public void OnRestart(string tag, DownloadRestart reason)
    {
        Restarts.Add((tag, reason));
    }

    public void OnFinished(string tag, DownloadResult result)
    {
        Finished.Add((tag, result));
    }

    public void OnRefused(string? tag, DownloadFailure reason)
    {
        Refused.Add((tag, reason));
    }

    public void OnCleanedUp(string? tag, CleanupReason reason)
    {
        CleanedUp.Add((tag, reason));
    }
}
