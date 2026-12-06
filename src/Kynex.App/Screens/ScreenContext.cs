using System;
using System.Threading;
using Kynex.App.Formatting;

namespace Kynex.App.Screens;

/// <summary>What each screen needs: the commands, the navigation and the formatter.</summary>
/// <param name="Services">The commands.</param>
/// <param name="Navigator">The navigation.</param>
/// <param name="Formatter">The value formatter.</param>
internal sealed record ScreenContext(AppServices Services, Navigator Navigator, ValueFormatter Formatter)
{
    /// <summary>Gets the token for a command. The app does not cancel a command once it starts.</summary>
    public static CancellationToken NoCancel => CancellationToken.None;

    /// <summary>
    /// Gets the time zone of the device now. Each read asks the clock again, so a zone change while the app runs shows
    /// at the next read (AC-024).
    /// </summary>
    public TimeZoneInfo TimeZone => Services.Clock.LocalTimeZone;
}
