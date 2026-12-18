namespace Kynex.Core.Updates;

/// <summary>The step of the updater.</summary>
public enum UpdatePhase
{
    /// <summary>No check has completed in this process, or the last check failed.</summary>
    Idle = 0,

    /// <summary>A check runs.</summary>
    Checking = 1,

    /// <summary>The installed app is the latest release.</summary>
    UpToDate = 2,

    /// <summary>A newer release is offered.</summary>
    Available = 3,

    /// <summary>The APK downloads or Kynex verifies it.</summary>
    Downloading = 4,

    /// <summary>The Android installer has the APK and asks the user.</summary>
    Installing = 5,
}
