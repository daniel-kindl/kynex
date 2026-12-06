namespace Kynex.Core.Updates;

/// <summary>The outcome of an update check.</summary>
public enum UpdateCheckOutcome
{
    /// <summary>No metadata key is pinned. The check sent no request.</summary>
    NotConfigured = 0,

    /// <summary>A scheduled check is not due yet. The status comes from the cache.</summary>
    NotDue = 1,

    /// <summary>GitHub limited the requests, and the reset time has not come. The status comes from the cache.</summary>
    RateLimited = 2,

    /// <summary>The check read the release data online.</summary>
    Completed = 3,

    /// <summary>A request failed. The status comes from the cache, and a retry is scheduled.</summary>
    Failed = 4,

    /// <summary>The update state store failed. Kynex offers no update, because it cannot keep its trusted sequences.</summary>
    StoreFailed = 5,
}
