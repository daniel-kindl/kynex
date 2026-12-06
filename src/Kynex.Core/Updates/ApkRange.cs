namespace Kynex.Core.Updates;

/// <summary>A request to resume a download: the HTTP "Range" from an offset and the "If-Range" validator.</summary>
/// <param name="Offset">The first byte that Kynex does not have yet.</param>
/// <param name="EntityTag">The strong entity tag of the first response.</param>
public sealed record ApkRange(long Offset, string EntityTag);
