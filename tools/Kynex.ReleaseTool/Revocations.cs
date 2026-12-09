using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Updates;

namespace Kynex.ReleaseTool;

/// <summary>
/// The reviewed, unsigned source of the revocation ledger, release/revocations.json. It has exactly two keys: "versions",
/// the revoked stable versions, and "apkSha256", the SHA-256 of each revoked APK in lowercase hex. Each list has no
/// duplicate. CI signs a ledger with this content at each release.
/// </summary>
/// <param name="Versions">The revoked versions.</param>
/// <param name="ApkSha256">The revoked APK hashes.</param>
internal sealed record Revocations(IReadOnlyList<string> Versions, IReadOnlyList<string> ApkSha256)
{
    private const int SHA256_HEX_LENGTH = 64;

    private static readonly JsonDocumentOptions Options = new() { AllowDuplicateProperties = false, MaxDepth = 4 };

    /// <summary>Gets a source with no revocation.</summary>
    public static Revocations Empty { get; } = new([], []);

    /// <summary>Reads the source.</summary>
    /// <param name="utf8">The file bytes.</param>
    /// <returns>The revocations, or null when the file is not a clear source.</returns>
    public static Revocations? Parse(ReadOnlySpan<byte> utf8)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(utf8.ToArray(), Options);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.EnumerateObject().Select(static property => property.Name).Order(StringComparer.Ordinal).SequenceEqual(["apkSha256", "versions"], StringComparer.Ordinal))
            {
                return null;
            }

            List<string>? versions = Texts(root.GetProperty("versions"), static text => string.Equals(ReleaseVersion.Parse(text)?.ToString(), text, StringComparison.Ordinal));
            List<string>? hashes = Texts(root.GetProperty("apkSha256"), IsSha256);
            return versions is null || hashes is null ? null : new Revocations(versions, hashes);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<string>? Texts(JsonElement array, Func<string, bool> valid)
    {
        if (array.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<string> texts = [];
        foreach (JsonElement item in array.EnumerateArray())
        {
            string? text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (text is null || !valid(text) || texts.Contains(text, StringComparer.Ordinal))
            {
                return null;
            }

            texts.Add(text);
        }

        return texts;
    }

    private static bool IsSha256(string text)
    {
        return text.Length == SHA256_HEX_LENGTH && text.All(static character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
    }
}
