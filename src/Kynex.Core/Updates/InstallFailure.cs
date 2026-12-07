namespace Kynex.Core.Updates;

/// <summary>Why Kynex did not hand the pending APK to the Android installer, or what the installer answered.</summary>
public enum InstallFailure
{
    /// <summary>No failure.</summary>
    None = 0,

    /// <summary>This build has no installer.</summary>
    NotAvailable = 1,

    /// <summary>No verified APK is pending.</summary>
    NotReady = 2,

    /// <summary>A workout is active or paused (R-049, UPD-F06). The APK stays pending.</summary>
    WorkoutOpen = 3,

    /// <summary>No metadata key is pinned in this build.</summary>
    NotConfigured = 4,

    /// <summary>The check before the installation failed, so Kynex could not confirm the release.</summary>
    CheckFailed = 5,

    /// <summary>The check before the installation did not confirm a fresh revocation ledger online (UPD-F05).</summary>
    RevocationNotFresh = 6,

    /// <summary>The check before the installation offered no release. A revoked release is removed (UPD-F04).</summary>
    NoCandidate = 7,

    /// <summary>The check before the installation offered another release than the pending APK.</summary>
    CandidateChanged = 8,

    /// <summary>The pending file no longer has the size or the SHA-256 of the manifest. Kynex removed it.</summary>
    FileChanged = 9,

    /// <summary>Android could not read the pending APK.</summary>
    ApkUnreadable = 10,

    /// <summary>The APK has another application ID than the manifest.</summary>
    PackageMismatch = 11,

    /// <summary>The APK has another version name, version code or min SDK than the manifest.</summary>
    VersionMismatch = 12,

    /// <summary>The APK is not signed only with the certificate of the manifest.</summary>
    SignerMismatch = 13,

    /// <summary>The free space is less than the APK plus the recovery snapshot of the update (UPD-F08).</summary>
    LowStorage = 14,

    /// <summary>Android does not allow Kynex to install apps. The user can allow it in the settings (UPD-F07).</summary>
    PermissionNeeded = 15,

    /// <summary>The user cancelled the Android installer. The app and the data did not change.</summary>
    Cancelled = 16,

    /// <summary>The Android installer did not accept the APK or failed. The app and the data did not change.</summary>
    InstallerFailed = 17,

    /// <summary>The app storage could not read the pending file.</summary>
    StorageFailed = 18,
}
