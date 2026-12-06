namespace Kynex.Core.Updates;

/// <summary>Why a request of the release source failed. It sets the retry (UPD-F01).</summary>
public enum RetryCategory
{
    /// <summary>No failure.</summary>
    None = 0,

    /// <summary>No network, a DNS or TLS failure, or a timeout.</summary>
    Offline = 1,

    /// <summary>GitHub limited the requests (403 or 429 with a rate limit). Kynex waits for the reset.</summary>
    RateLimited = 2,

    /// <summary>A 5xx response.</summary>
    ServerError = 3,

    /// <summary>A 4xx response that is not a rate limit or a missing file.</summary>
    ClientError = 4,

    /// <summary>A response that is too large, malformed, or redirected to a host that is not official.</summary>
    InvalidResponse = 5,
}
