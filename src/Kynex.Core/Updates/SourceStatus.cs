namespace Kynex.Core.Updates;

/// <summary>The status of a request of the release source.</summary>
public enum SourceStatus
{
    /// <summary>The source returned new data.</summary>
    Fetched = 0,

    /// <summary>The data did not change since the cached entity tag (HTTP 304).</summary>
    NotModified = 1,

    /// <summary>The file does not exist (HTTP 404).</summary>
    NotFound = 2,

    /// <summary>The request failed. The retry category says why.</summary>
    Failed = 3,
}
