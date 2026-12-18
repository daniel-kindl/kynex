namespace Kynex.Core.Updates;

/// <summary>Why the last update step did not complete.</summary>
public enum UpdateProblem
{
    /// <summary>No problem.</summary>
    None = 0,

    /// <summary>The check that the user started could not reach GitHub or read its answer.</summary>
    CheckFailed = 1,

    /// <summary>The download did not complete.</summary>
    DownloadFailed = 2,

    /// <summary>The file does not have the size or the digest that GitHub gives.</summary>
    FileMismatch = 3,

    /// <summary>Android could not read the file as an APK.</summary>
    NotAnApk = 4,

    /// <summary>The APK is another app.</summary>
    WrongPackage = 5,

    /// <summary>The APK has another version code than the offered release.</summary>
    WrongVersion = 6,

    /// <summary>The APK is not signed by exactly the certificate of the installed app.</summary>
    WrongSigner = 7,

    /// <summary>A workout is active or paused.</summary>
    WorkoutOpen = 8,

    /// <summary>Kynex may not ask Android to install apps. The user allows it in the Android setting.</summary>
    NeedsPermission = 9,

    /// <summary>The Android installer failed.</summary>
    InstallFailed = 10,

    /// <summary>The user cancelled the Android installer.</summary>
    InstallCancelled = 11,
}
