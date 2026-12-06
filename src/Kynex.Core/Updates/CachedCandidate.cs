using System;

namespace Kynex.Core.Updates;

/// <summary>The signed manifest of the selected release. Kynex verifies it again before it shows it offline.</summary>
/// <param name="Manifest">The manifest bytes.</param>
/// <param name="Signature">The detached signature.</param>
public sealed record CachedCandidate(ReadOnlyMemory<byte> Manifest, ReadOnlyMemory<byte> Signature)
{
    /// <summary>Gets the clean release notes, or an empty string. They are not signed.</summary>
    public string Notes { get; init; } = string.Empty;
}
