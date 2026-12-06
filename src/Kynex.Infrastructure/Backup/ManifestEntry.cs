namespace Kynex.Infrastructure.Backup;

/// <summary>One data entry of a backup file as the manifest gives it.</summary>
/// <param name="Name">The entry name.</param>
/// <param name="Size">The uncompressed size in bytes.</param>
/// <param name="Sha256">The SHA-256 of the uncompressed bytes in lower-case hexadecimal.</param>
internal sealed record ManifestEntry(string Name, long Size, string Sha256);
