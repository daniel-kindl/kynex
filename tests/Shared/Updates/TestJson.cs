using System;
using System.Text;

namespace Kynex.Tests.Updates;

/// <summary>
/// Turns test JSON written with single quotes into bytes with double quotes. The single quotes keep the test data
/// readable with no escapes.
/// </summary>
internal static class TestJson
{
    /// <summary>Returns the UTF-8 bytes of the text, with each single quote changed to a double quote.</summary>
    /// <param name="singleQuoted">The text.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Bytes(string singleQuoted)
    {
        ArgumentNullException.ThrowIfNull(singleQuoted);
        return Encoding.UTF8.GetBytes(singleQuoted.Replace('\'', '"'));
    }
}
