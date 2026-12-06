using System;
using System.Globalization;
using System.Text;

namespace Kynex.Core.Updates;

/// <summary>
/// Makes the notes of a GitHub release safe to show as plain text (R-045). The notes are not signed, so Kynex never uses
/// them for a decision and never renders them as Markdown or HTML. It keeps the line breaks and tabs, removes the other
/// control and format characters, and cuts the text at <see cref="MaxLength"/>.
/// </summary>
public static class ReleaseNotes
{
    private const char ELLIPSIS = '…';

    /// <summary>Gets the most characters that Kynex shows.</summary>
    public static int MaxLength => 8000;

    /// <summary>Cleans the notes.</summary>
    /// <param name="notes">The notes from the release, or null.</param>
    /// <returns>The clean notes, or an empty string.</returns>
    public static string Clean(string? notes)
    {
        if (string.IsNullOrEmpty(notes))
        {
            return string.Empty;
        }

        string lines = notes.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        StringBuilder clean = new(Math.Min(lines.Length, MaxLength + 1));
        foreach (char character in lines)
        {
            if (Keeps(character))
            {
                _ = clean.Append(character);
            }
        }

        string text = clean.ToString().Trim();
        if (text.Length <= MaxLength)
        {
            return text;
        }

        int cut = MaxLength - 1;
        if (char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return string.Concat(text.AsSpan(0, cut), ELLIPSIS.ToString());
    }

    private static bool Keeps(char character)
    {
        return character is '\n' or '\t'
            || CharUnicodeInfo.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format);
    }
}
