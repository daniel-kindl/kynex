namespace Kynex.Core.Updates;

/// <summary>Why Kynex did not start or did not complete an update download.</summary>
public enum DownloadFailure
{
    /// <summary>No failure.</summary>
    None = 0,

    /// <summary>The free space is less than the rest of the APK plus a reserve. Kynex sent no request.</summary>
    LowStorage = 1,

    /// <summary>No network, or the network stopped. The partial file stays for a resume.</summary>
    Offline = 2,

    /// <summary>GitHub limited the requests for longer than Kynex waits. The partial file stays.</summary>
    RateLimited = 3,

    /// <summary>The server answered with 5xx after each retry. The partial file stays.</summary>
    ServerError = 4,

    /// <summary>The server answered with a 4xx that Kynex does not retry. Kynex removed the file.</summary>
    ClientError = 5,

    /// <summary>The response was malformed or redirected to a host that is not official. Kynex removed the file.</summary>
    InvalidResponse = 6,

    /// <summary>The file is not the size in the signed manifest (UPD-F03). Kynex removed it.</summary>
    SizeMismatch = 7,

    /// <summary>The file does not have the SHA-256 in the signed manifest (UPD-F03). Kynex removed it.</summary>
    HashMismatch = 8,

    /// <summary>The app storage could not write or read the file. Kynex removed it.</summary>
    StorageFailed = 9,

    /// <summary>No metadata key is pinned in this build, so Kynex has no trusted release to download.</summary>
    NotConfigured = 10,

    /// <summary>The check before the download offered no release.</summary>
    NoCandidate = 11,

    /// <summary>The check before the download did not confirm a fresh revocation ledger online (UPD-F05).</summary>
    RevocationNotFresh = 12,

    /// <summary>The check before the download offered another release than the user chose. Kynex asks again.</summary>
    CandidateChanged = 13,

    /// <summary>The check before the download failed, so Kynex could not confirm the release.</summary>
    CheckFailed = 14,

    /// <summary>The system did not accept the transfer job.</summary>
    NotScheduled = 15,
}
