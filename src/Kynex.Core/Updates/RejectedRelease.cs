namespace Kynex.Core.Updates;

/// <summary>A release that Kynex does not offer, with the reason.</summary>
/// <param name="Tag">The release tag. It is public and holds no personal data.</param>
/// <param name="Rejection">The reason.</param>
public sealed record RejectedRelease(string Tag, ReleaseRejection Rejection);
