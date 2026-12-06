using System;

namespace Kynex.Core.Updates;

/// <summary>One asset of a published release.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Size">The size in bytes.</param>
/// <param name="IsUploaded">True when the upload is complete.</param>
/// <param name="Digest">The digest that GitHub reports, for example "sha256:" and a hex digest, or null when it reports none.</param>
/// <param name="DownloadUri">The download URL.</param>
public sealed record ReleaseAsset(string Name, long Size, bool IsUploaded, string? Digest, Uri DownloadUri);
