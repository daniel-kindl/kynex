using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kynex.ReleaseTool;

/// <summary>
/// Reads the signer certificates that "apksigner verify --print-certs" prints. Build-tools 36 writes "Signer #1 certificate
/// SHA-256 digest", and build-tools 37 writes "V3.0 Signer: certificate SHA-256 digest". A source stamp is not a signer.
/// </summary>
internal static partial class ApkSigners
{
    /// <summary>Reads the SHA-256 digest of each signer certificate.</summary>
    /// <param name="text">The output of apksigner.</param>
    /// <returns>The digests in lowercase hex, in signer order.</returns>
    public static IReadOnlyList<string> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. DigestPattern.Matches(text).Select(static digest => Convert.ToHexStringLower(Convert.FromHexString(digest.Groups["digest"].ValueSpan)))];
    }

    [GeneratedRegex(@"^(Signer #[0-9]+|V[0-9]+(\.[0-9]+)? Signer( #[0-9]+)?:) certificate SHA-256 digest: (?<digest>[0-9A-Fa-f]{64})\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DigestPattern { get; }
}
