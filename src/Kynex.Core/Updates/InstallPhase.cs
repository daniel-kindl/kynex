namespace Kynex.Core.Updates;

/// <summary>What the installation does now, for the update screen.</summary>
public enum InstallPhase
{
    /// <summary>No installation runs.</summary>
    Idle = 0,

    /// <summary>Kynex runs the checks before the installation.</summary>
    Checking = 1,

    /// <summary>The Android installer has the APK and asks the user to confirm.</summary>
    HandedOff = 2,
}
