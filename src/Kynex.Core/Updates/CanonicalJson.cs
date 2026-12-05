using System;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Kynex.Core.Updates;

/// <summary>
/// Reads signed update metadata only in its one canonical form (UPD-001 step 3). The form is UTF-8 JSON with no byte
/// order mark and no whitespace. Object keys are in ordinal order with no duplicates. Numbers are integers with no
/// fraction, no exponent and no leading zero. Strings are printable ASCII with no quote, no backslash and no escape.
/// "jq -cSj ." writes this form for such data. Each value has exactly one encoding, so no reader can see other
/// data than the signer signed.
/// </summary>
internal static class CanonicalJson
{
    private const int MAX_DEPTH = 16;

    private static readonly JsonDocumentOptions Options = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = MAX_DEPTH,
        AllowDuplicateProperties = false,
    };

    /// <summary>Reads a canonical JSON object.</summary>
    /// <param name="utf8">The bytes.</param>
    /// <param name="maxBytes">The largest accepted length.</param>
    /// <returns>The document, or null when the bytes are too long, are not JSON or are not in the canonical form.</returns>
    public static JsonDocument? Parse(ReadOnlySpan<byte> utf8, int maxBytes)
    {
        if (utf8.Length > maxBytes)
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(utf8.ToArray(), Options);
        }
        catch (JsonException)
        {
            return null;
        }

        StringBuilder canonical = new(utf8.Length);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !TryWrite(document.RootElement, canonical)
            || canonical.Length != utf8.Length
            || !Encoding.ASCII.GetBytes(canonical.ToString()).AsSpan().SequenceEqual(utf8))
        {
            document.Dispose();
            return null;
        }

        return document;
    }

    private static bool TryWrite(JsonElement element, StringBuilder output)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => TryWriteObject(element, output),
            JsonValueKind.Array => TryWriteArray(element, output),
            JsonValueKind.String => TryWriteString(element.GetString()!, output),
            JsonValueKind.Number => TryWriteNumber(element, output),
            JsonValueKind.True => Append(output, "true"),
            JsonValueKind.False => Append(output, "false"),
            JsonValueKind.Undefined => false,
            JsonValueKind.Null => false,
            _ => false,
        };
    }

    private static bool TryWriteObject(JsonElement element, StringBuilder output)
    {
        output.Append('{');
        string? previous = null;
        bool first = true;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (previous is not null && string.CompareOrdinal(previous, property.Name) >= 0)
            {
                return false;
            }

            if (!first)
            {
                output.Append(',');
            }

            if (!TryWriteString(property.Name, output))
            {
                return false;
            }

            output.Append(':');
            if (!TryWrite(property.Value, output))
            {
                return false;
            }

            previous = property.Name;
            first = false;
        }

        output.Append('}');
        return true;
    }

    private static bool TryWriteArray(JsonElement element, StringBuilder output)
    {
        output.Append('[');
        bool first = true;
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (!first)
            {
                output.Append(',');
            }

            if (!TryWrite(item, output))
            {
                return false;
            }

            first = false;
        }

        output.Append(']');
        return true;
    }

    private static bool TryWriteString(string value, StringBuilder output)
    {
        foreach (char character in value)
        {
            if (character is < ' ' or > '~' or '"' or '\\')
            {
                return false;
            }
        }

        output.Append('"').Append(value).Append('"');
        return true;
    }

    private static bool TryWriteNumber(JsonElement element, StringBuilder output)
    {
        if (!element.TryGetInt64(out long value))
        {
            return false;
        }

        output.Append(value.ToString(CultureInfo.InvariantCulture));
        return true;
    }

    private static bool Append(StringBuilder output, string value)
    {
        output.Append(value);
        return true;
    }
}
