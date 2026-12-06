namespace Kynex.Core.Updates;

/// <summary>What the updater does now, for the update screen.</summary>
public enum UpdatePhase
{
    /// <summary>Nothing runs.</summary>
    Idle = 0,

    /// <summary>The user asked for a download. The transfer waits for the system to start it, or checks the release.</summary>
    Waiting = 1,

    /// <summary>The transfer runs. The progress is measured.</summary>
    Downloading = 2,

    /// <summary>The verified APK is pending. It still needs the checks of the installer.</summary>
    Ready = 3,

    /// <summary>The download did not start or did not complete. The failure says why.</summary>
    Failed = 4,

    /// <summary>The system stopped the transfer. The partial file stays, and the transfer resumes later.</summary>
    Interrupted = 5,
}
