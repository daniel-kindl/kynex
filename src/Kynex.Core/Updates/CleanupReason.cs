namespace Kynex.Core.Updates;

/// <summary>Why Kynex removed the update download files (UPD-001 step 6, R-054).</summary>
public enum CleanupReason
{
    /// <summary>The user cancelled the download.</summary>
    Cancelled = 0,

    /// <summary>The download failed with a failure that a retry cannot fix.</summary>
    Failed = 1,

    /// <summary>A partial download is older than its time to live.</summary>
    Expired = 2,

    /// <summary>A file had no record, or a record had no file.</summary>
    Orphan = 3,

    /// <summary>The revocation ledger revokes the version or the APK hash (UPD-F04).</summary>
    Revoked = 4,

    /// <summary>A fresh check offers another release, or a download of another release starts.</summary>
    Obsolete = 5,

    /// <summary>The installed version code is the same or higher.</summary>
    Installed = 6,

    /// <summary>The verified file no longer has the size or the SHA-256 of the manifest (UPD-F03).</summary>
    Altered = 7,

    /// <summary>The APK does not agree with the signed manifest, or Android cannot read it (AC-043).</summary>
    Rejected = 8,
}
