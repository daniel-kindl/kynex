using System.Collections.Generic;
using Kynex.App.Text;

namespace Kynex.App.Tests.Support;

/// <summary>English text for presentation tests that run without the Avalonia resources.</summary>
internal sealed class FakeText : ITextSource
{
    private static readonly Dictionary<string, string> s_text = new(System.StringComparer.Ordinal)
    {
        [TextKey.WEIGHT_KILOGRAMS] = "{0} kg",
        [TextKey.WEIGHT_POUNDS] = "{0} lb",
        [TextKey.DISTANCE_KILOMETRES] = "{0} km",
        [TextKey.DISTANCE_MILES] = "{0} mi",
        [TextKey.VALUE_ABSENT] = "Not recorded",
        [TextKey.SET_WEIGHT_REPS] = "{0} × {1}",
        [TextKey.SET_NUMBER] = "Set {0}",
        [TextKey.HEART_RATE_BPM] = "{0} bpm",
        [TextKey.HEART_RATE_FROM] = "From {0}",
        [TextKey.HEART_RATE_CONNECTING] = "Connecting to {0}",
        [TextKey.HEART_RATE_WAITING] = "Waiting for {0}",
        [TextKey.HEART_RATE_NO_CONTACT] = "No contact on {0}",
        [TextKey.HEART_RATE_STALE] = "No recent reading from {0}",
        [TextKey.HEART_RATE_RECONNECTING] = "Reconnecting to {0}",
        [TextKey.SENSOR_USE] = "Use {0}",
        [TextKey.RECOVERY_STOPPED_AT] = "Kynex stopped recording at {0}.",
        [TextKey.ADD_ACTIVITY_NAME] = "Add {0}",
        [TextKey.SELECT_ACTIVITY_NAME] = "Select {0}",
        [TextKey.HEART_RATE_GAP] = "No heart rate from {0} to {1}. Kynex was not recording.",
        [TextKey.TIME_RANGE] = "{0} to {1}",
        [TextKey.TIME_NEXT_DAY] = "{0} (next day)",
        [TextKey.DELETE_WORKOUT_TITLE] = "Delete the workout of {0} at {1}?",
    };

    public string Get(string key)
    {
        return s_text.TryGetValue(key, out string? value) ? value : "[" + key + "]";
    }

    public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? text)
    {
        return s_text.TryGetValue(key, out text);
    }
}
