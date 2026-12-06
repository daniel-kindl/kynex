namespace Kynex.Core.HealthSync;

/// <summary>The category of a failed Health Connect call. It sets what the sync does next.</summary>
public enum HealthFailure
{
    /// <summary>No failure: the call succeeded.</summary>
    None = 0,

    /// <summary>The user did not grant, or revoked, a permission that the call needs. The sync waits for a grant.</summary>
    PermissionDenied = 1,

    /// <summary>Health Connect is not available now. The sync tries again later.</summary>
    Unavailable = 2,

    /// <summary>Health Connect limited the calls of the app. The sync tries again later.</summary>
    RateLimited = 3,

    /// <summary>An I/O failure, an internal failure or a timeout. The sync tries again later.</summary>
    Transient = 4,

    /// <summary>Health Connect refused the request as not valid. Another try of the same request fails again.</summary>
    Rejected = 5,

    /// <summary>The change token expired. The import reads its full window again.</summary>
    TokenExpired = 6,
}
