using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kynex.Core.Updates;

/// <summary>Reads the typed fields of canonical update metadata. Each reader returns null for a wrong type or range.</summary>
internal static class MetadataText
{
    private const int SHA256_HEX_LENGTH = 64;

    /// <summary>Returns true when the text is a SHA-256 in lowercase hex.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True for 64 lowercase hex digits.</returns>
    public static bool IsSha256(string? text)
    {
        return text is { Length: SHA256_HEX_LENGTH } && text.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
    }

    /// <summary>Returns the SHA-256 of bytes in lowercase hex.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The digest.</returns>
    public static string Sha256(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    /// <summary>Returns true when the object has exactly these keys.</summary>
    /// <param name="element">The object.</param>
    /// <param name="names">The keys.</param>
    /// <returns>True when no key is missing and no key is extra.</returns>
    public static bool HasExactly(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        int count = element.EnumerateObject().Count();
        return count == names.Length && names.All(name => element.TryGetProperty(name, out _));
    }

    /// <summary>Reads an integer field in a range.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The key.</param>
    /// <param name="minimum">The lowest value.</param>
    /// <param name="maximum">The highest value.</param>
    /// <returns>The value, or null.</returns>
    public static long? Integer(JsonElement element, string name, long minimum, long maximum)
    {
        return element.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out long number)
            && number >= minimum
            && number <= maximum
            ? number
            : null;
    }

    /// <summary>Reads a string field.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The key.</param>
    /// <returns>The value, or null.</returns>
    public static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>Reads an array of distinct strings.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The key.</param>
    /// <returns>The values in order, or null when an item is not a string or appears twice.</returns>
    public static IReadOnlyList<string>? DistinctTexts(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<string> items = [];
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            items.Add(item.GetString()!);
        }

        return new HashSet<string>(items, StringComparer.Ordinal).Count == items.Count ? items : null;
    }
}
