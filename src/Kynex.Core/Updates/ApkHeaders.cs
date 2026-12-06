namespace Kynex.Core.Updates;

/// <summary>The headers of an APK response that the download checks.</summary>
public sealed record ApkHeaders
{
    /// <summary>Gets no headers.</summary>
    public static ApkHeaders None { get; } = new();

    /// <summary>Gets the entity tag as the server sent it, or null.</summary>
    public string? EntityTag { get; init; }

    /// <summary>Gets the length of the body from "Content-Length", or null.</summary>
    public long? Length { get; init; }

    /// <summary>Gets the first byte of a partial response from "Content-Range", or null.</summary>
    public long? RangeStart { get; init; }

    /// <summary>Gets the last byte of a partial response from "Content-Range", or null.</summary>
    public long? RangeEnd { get; init; }

    /// <summary>Gets the size of the whole file from "Content-Range", or null.</summary>
    public long? RangeTotal { get; init; }

    /// <summary>Gets a value indicating whether the entity tag is a strong validator, so that a resume can use it.</summary>
    public bool HasStrongEntityTag => EntityTag is { Length: > 2 } tag && tag[0] == '"' && tag[^1] == '"';
}
