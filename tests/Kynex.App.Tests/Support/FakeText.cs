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
    };

    public string Get(string key)
    {
        return s_text.TryGetValue(key, out string? value) ? value : "[" + key + "]";
    }
}
