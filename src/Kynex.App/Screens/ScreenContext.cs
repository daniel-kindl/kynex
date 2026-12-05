using System;
using System.Threading;
using Kynex.App.Formatting;

namespace Kynex.App.Screens;

/// <summary>What each screen needs: the commands, the navigation, the formatter and the local time zone.</summary>
/// <param name="Services">The commands.</param>
/// <param name="Navigator">The navigation.</param>
/// <param name="Formatter">The value formatter.</param>
/// <param name="TimeZone">The local time zone.</param>
internal sealed record ScreenContext(AppServices Services, Navigator Navigator, ValueFormatter Formatter, TimeZoneInfo TimeZone)
{
    /// <summary>Gets the token for a command. The app does not cancel a command once it starts.</summary>
    public static CancellationToken NoCancel => CancellationToken.None;
}
