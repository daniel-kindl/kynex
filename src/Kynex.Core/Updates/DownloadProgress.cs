namespace Kynex.Core.Updates;

/// <summary>The measured progress of a download.</summary>
/// <param name="Bytes">The bytes on disk.</param>
/// <param name="Total">The size of the APK from the signed manifest.</param>
public sealed record DownloadProgress(long Bytes, long Total);
