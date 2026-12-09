using System;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace Kynex.ReleaseTool;

/// <summary>
/// Reads and writes the ApplicationDisplayVersion and the ApplicationVersion of the Android project. Each must be in the
/// project exactly once. A write changes only the two values and keeps the rest of the text.
/// </summary>
internal static class AndroidVersionSource
{
    private const string DISPLAY = "ApplicationDisplayVersion";
    private const string CODE = "ApplicationVersion";

    /// <summary>Reads the version of the project.</summary>
    /// <param name="csproj">The project text.</param>
    /// <returns>The version, or null when the project does not have exactly one strict value of each.</returns>
    public static AndroidVersion? Read(string csproj)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(csproj);
        }
        catch (XmlException)
        {
            return null;
        }

        string? display = Single(document, DISPLAY);
        string? code = Single(document, CODE);
        bool valid = AppVersion.Parse(display) is not null
            && long.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out long number)
            && number > 0;
        return valid ? new AndroidVersion(display!, long.Parse(code!, NumberStyles.None, CultureInfo.InvariantCulture)) : null;
    }

    /// <summary>Writes a new version to the project text.</summary>
    /// <param name="csproj">The project text. <see cref="Read"/> must accept it.</param>
    /// <param name="version">The new version.</param>
    /// <returns>The new project text.</returns>
    /// <exception cref="ArgumentException">The project does not have exactly one value of each.</exception>
    public static string Write(string csproj, AppVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        if (Read(csproj) is null)
        {
            throw new ArgumentException("The project does not have exactly one version and one version code.", nameof(csproj));
        }

        string text = Replace(csproj, DISPLAY, version.ToString());
        return Replace(text, CODE, version.VersionCode.ToString(CultureInfo.InvariantCulture));
    }

    private static string? Single(XDocument document, string name)
    {
        XElement[] elements = [.. document.Descendants().Where(element => string.Equals(element.Name.LocalName, name, StringComparison.Ordinal))];
        return elements.Length == 1 ? elements[0].Value : null;
    }

    private static string Replace(string text, string name, string value)
    {
        string open = "<" + name + ">";
        string close = "</" + name + ">";
        int found = text.IndexOf(open, StringComparison.Ordinal);
        int start = found + open.Length;
        int end = found < 0 ? -1 : text.IndexOf(close, start, StringComparison.Ordinal);
        return end < 0
            ? throw new ArgumentException("The project must write " + open + " with no attribute.", nameof(text))
            : string.Concat(text.AsSpan(0, start), value, text.AsSpan(end));
    }
}
