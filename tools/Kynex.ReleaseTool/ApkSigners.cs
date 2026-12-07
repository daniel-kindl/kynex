using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kynex.ReleaseTool;

/// <summary>Reads the signer certificates that "apksigner verify --print-certs" prints.</summary>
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

    [GeneratedRegex(@"^Signer #[0-9]+ certificate SHA-256 digest: (?<digest>[0-9A-Fa-f]{64})\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DigestPattern { get; }
}
