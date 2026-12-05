namespace Kynex.Core.Updates;

/// <summary>Why Kynex does not offer a release, or does not trust a piece of update metadata.</summary>
public enum ReleaseRejection
{
    /// <summary>The release is a draft or a pre-release (R-042).</summary>
    NotStable = 0,

    /// <summary>The release tag is not "v" and a strict stable SemVer version.</summary>
    InvalidTag = 1,

    /// <summary>The release or the metadata belongs to another repository (R-042).</summary>
    ForeignRepository = 2,

    /// <summary>An asset URL is not the official download URL of the canonical repository (UPD-001 step 2).</summary>
    ForeignAsset = 3,

    /// <summary>The release does not have exactly one APK, the manifest, its signature and the ledger (UPD-001 step 9).</summary>
    Incomplete = 4,

    /// <summary>An asset of the release is not completely uploaded.</summary>
    AssetNotUploaded = 5,

    /// <summary>The APK asset does not match the name, the size or the digest in the manifest.</summary>
    AssetMismatch = 6,

    /// <summary>The metadata is larger than its limit.</summary>
    Oversized = 7,

    /// <summary>The signature is missing or not valid for the pinned key (C-013).</summary>
    InvalidSignature = 8,

    /// <summary>The signed bytes are not in the canonical JSON form.</summary>
    NotCanonical = 9,

    /// <summary>The metadata has a schema version that Kynex does not know.</summary>
    UnknownSchema = 10,

    /// <summary>A field is missing, extra, of the wrong type or out of its range.</summary>
    Malformed = 11,

    /// <summary>The metadata disagrees with itself, with the release or with metadata that Kynex trusted before.</summary>
    ConflictingMetadata = 12,

    /// <summary>The manifest is for another application ID.</summary>
    ForeignApplication = 13,

    /// <summary>The manifest names an APK signing certificate that is not the pinned one.</summary>
    ForeignCertificate = 14,

    /// <summary>The metadata has a lower sequence than metadata that Kynex trusted before (UPD-F05).</summary>
    Replayed = 15,

    /// <summary>The revocation ledger revokes the release version or its APK (R-053).</summary>
    Revoked = 16,

    /// <summary>The release is not newer than the installed release in version and version code.</summary>
    NotNewer = 17,

    /// <summary>The release needs a newer Android SDK or another ABI than the device has.</summary>
    Incompatible = 18,
}
