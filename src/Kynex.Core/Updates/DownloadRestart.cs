namespace Kynex.Core.Updates;

/// <summary>Why Kynex discarded a partial file and started again from byte 0 (UPD-F02).</summary>
public enum DownloadRestart
{
    /// <summary>The partial file has no strong entity tag, so Kynex cannot prove that the bytes match.</summary>
    NoValidator = 0,

    /// <summary>The server sent the whole file for a range request, for example because the file changed.</summary>
    RangeIgnored = 1,

    /// <summary>The server refused the range (HTTP 416).</summary>
    RangeRefused = 2,

    /// <summary>A partial response had another entity tag or a weak one.</summary>
    ValidatorChanged = 3,

    /// <summary>A partial response had a "Content-Range" that does not continue the file.</summary>
    WrongRange = 4,
}
