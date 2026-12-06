using System;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class ReleaseNotesTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("  \r\n ", "")]
    [InlineData("Line one\r\nLine two\rLine three", "Line one\nLine two\nLine three")]
    [InlineData("Tab\tstays", "Tab\tstays")]
    [InlineData("Bell\u0007, escape\u001b[31m and delete\u007f go", "Bell, escape[31m and delete go")]
    [InlineData("Bidi ‮override‬ and zero width​ go", "Bidi override and zero width go")]
    [InlineData("\n\nTrimmed\n\n", "Trimmed")]
    public void CleansTheTextToPlainLines(string? notes, string expected)
    {
        Assert.Equal(expected, ReleaseNotes.Clean(notes));
    }

    [Fact]
    public void CutsLongNotesAtTheLimitWithAnEllipsis()
    {
        string notes = new('a', ReleaseNotes.MaxLength + 100);

        string clean = ReleaseNotes.Clean(notes);

        Assert.Equal(ReleaseNotes.MaxLength, clean.Length);
        Assert.EndsWith("…", clean, StringComparison.Ordinal);
    }

    [Fact]
    public void NeverCutsASurrogatePair()
    {
        string notes = new string('a', ReleaseNotes.MaxLength - 2) + "\U0001F600tail";

        string clean = ReleaseNotes.Clean(notes);

        Assert.False(char.IsHighSurrogate(clean[^2]));
        Assert.True(clean.Length <= ReleaseNotes.MaxLength);
    }
}
