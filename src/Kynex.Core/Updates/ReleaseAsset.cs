using System;

namespace Kynex.Core.Updates;

/// <summary>One uploaded file of a GitHub release.</summary>
/// <param name="Name">The file name.</param>
/// <param name="DownloadUrl">The download address that GitHub gives.</param>
/// <param name="Size">The size in bytes.</param>
/// <param name="Sha256">The SHA-256 of the file as lowercase hex, when GitHub gives it, or null.</param>
public sealed record ReleaseAsset(string Name, Uri DownloadUrl, long Size, string? Sha256);
