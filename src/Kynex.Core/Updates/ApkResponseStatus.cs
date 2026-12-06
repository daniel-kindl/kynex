namespace Kynex.Core.Updates;

/// <summary>The status of an APK response.</summary>
public enum ApkResponseStatus
{
    /// <summary>The whole file (HTTP 200).</summary>
    Full = 0,

    /// <summary>A part of the file (HTTP 206).</summary>
    Partial = 1,

    /// <summary>The server refused the range (HTTP 416).</summary>
    RangeNotSatisfiable = 2,

    /// <summary>The request failed. The retry category says why.</summary>
    Failed = 3,
}
