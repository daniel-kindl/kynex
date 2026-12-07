namespace Kynex.Core.Updates;

/// <summary>
/// Receives the diagnostic events of the update downloads: the retries, the restarts, the results, the refusals and the
/// cleanups. The events have the public release tag and categories. They have no URL, no entity tag, no path and no
/// health data (R-054).
/// </summary>
public interface IUpdateDownloadListener
{
    /// <summary>Reports a retry after a transient failure.</summary>
    /// <param name="retry">The retry.</param>
    void OnRetry(DownloadRetry retry);

    /// <summary>Reports that Kynex discarded a partial file and started again.</summary>
    /// <param name="tag">The release tag.</param>
    /// <param name="reason">Why.</param>
    void OnRestart(string tag, DownloadRestart reason);

    /// <summary>Reports the end of a download run.</summary>
    /// <param name="tag">The release tag.</param>
    /// <param name="result">The result.</param>
    void OnFinished(string tag, DownloadResult result);

    /// <summary>Reports a download that Kynex did not start.</summary>
    /// <param name="tag">The release tag that the user chose, or null.</param>
    /// <param name="reason">Why.</param>
    void OnRefused(string? tag, DownloadFailure reason);

    /// <summary>Reports that Kynex removed the download files.</summary>
    /// <param name="tag">The release tag of the record, or null when there was no record.</param>
    /// <param name="reason">Why.</param>
    void OnCleanedUp(string? tag, CleanupReason reason);

    /// <summary>Reports what the app start did with a download that the user asked for and that no run works on.</summary>
    /// <param name="tag">The release tag that the user chose, or null.</param>
    /// <param name="recovery">What Kynex did.</param>
    void OnRecovered(string? tag, TransferRecovery recovery);

    /// <summary>Reports that Kynex did not hand the pending APK to the installer, or what the installer answered.</summary>
    /// <param name="tag">The release tag of the pending APK, or null.</param>
    /// <param name="reason">Why. It never has a workout detail.</param>
    void OnInstallFailed(string? tag, InstallFailure reason);

    /// <summary>Reports that Kynex handed the pending APK to the Android installer.</summary>
    /// <param name="tag">The release tag.</param>
    void OnInstallHandedOff(string tag);
}
