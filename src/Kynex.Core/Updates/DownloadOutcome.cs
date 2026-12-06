namespace Kynex.Core.Updates;

/// <summary>How a download run ended.</summary>
public enum DownloadOutcome
{
    /// <summary>The APK has the size and the SHA-256 of the signed manifest. It is the pending APK.</summary>
    Ready = 0,

    /// <summary>The run stopped. The failure says why.</summary>
    Failed = 1,

    /// <summary>The system or the app stopped the run. The partial file stays for a resume.</summary>
    Interrupted = 2,
}
