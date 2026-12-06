using System;
using Android.Content;

namespace Kynex.Android.Platform;

/// <summary>
/// Tells .NET that the time zone of the device changed. .NET keeps the local time zone until
/// <see cref="TimeZoneInfo.ClearCachedData"/>, so without this receiver a process that lives across a zone change, for
/// example during travel with the recording service, would show and store the old zone (AC-024).
/// </summary>
internal sealed class TimeZoneChangeReceiver : BroadcastReceiver
{
    /// <summary>Clears the cached local time zone when the device zone changes.</summary>
    /// <param name="context">The context of the receiver.</param>
    /// <param name="intent">The broadcast.</param>
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (string.Equals(intent?.Action, Intent.ActionTimezoneChanged, StringComparison.Ordinal))
        {
            TimeZoneInfo.ClearCachedData();
        }
    }
}
