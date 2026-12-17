namespace Kynex.ReleaseTool;

/// <summary>Why the release tool refuses a release.</summary>
internal enum ReleaseProblem
{
    /// <summary>No problem.</summary>
    None = 0,

    /// <summary>The version is not a stable SemVer version, or the version code is not positive.</summary>
    InvalidVersion = 1,


    /// <summary>The version code is not higher than the version code of the last release.</summary>
    VersionCodeNotHigher = 3,


    /// <summary>aapt2 gave no package, version, minimum SDK or ABI.</summary>
    BadgingUnreadable = 5,

    /// <summary>The APK does not have exactly one signer.</summary>
    NotOneSigner = 6,

    /// <summary>The signing certificate is not the pinned certificate.</summary>
    ForeignCertificate = 7,

    /// <summary>The APK has another application ID than the pinned one.</summary>
    ForeignApplication = 8,

    /// <summary>The version or the version code of the APK is not the release input.</summary>
    VersionMismatch = 9,

    /// <summary>The APK does not have the arm64-v8a and x86_64 code.</summary>
    NotUniversal = 10,

    /// <summary>The APK file name is not "kynex-" and the version and ".apk".</summary>
    ApkName = 11,


    /// <summary>The draft has an asset that a release must not have.</summary>
    ExtraAsset = 13,

    /// <summary>The draft does not have exactly one APK.</summary>
    NotOneApk = 14,







    /// <summary>The draft has no release notes.</summary>
    NoReleaseNotes = 21,

    /// <summary>There is no commit since the latest release tag.</summary>
    NothingToRelease = 22,

    /// <summary>The Unreleased section of the changelog has no entry.</summary>
    NoUnreleasedNotes = 23,

    /// <summary>The tag of the new version exists.</summary>
    TagExists = 24,

    /// <summary>The Android project does not have exactly one strict version and one version code.</summary>
    VersionSourceInvalid = 25,

    /// <summary>The changelog has no Unreleased heading.</summary>
    ChangelogInvalid = 26,

}
