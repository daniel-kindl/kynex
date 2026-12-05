using Kynex.App.Formatting;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The names of the cardio kinds.</summary>
internal static class CardioNames
{
    /// <summary>Gets the name of a cardio kind in the language of the app.</summary>
    /// <param name="formatter">The value formatter.</param>
    /// <param name="type">The cardio kind.</param>
    /// <returns>For example "Indoor cycling".</returns>
    public static string Of(ValueFormatter formatter, CardioType type)
    {
        System.ArgumentNullException.ThrowIfNull(formatter);
        return formatter.Format(type switch
        {
            CardioType.IndoorCycling => TextKey.CARDIO_INDOOR_CYCLING,
            CardioType.Running => TextKey.CARDIO_RUNNING,
            CardioType.Walking => TextKey.CARDIO_WALKING,
            CardioType.GenericCardio => TextKey.CARDIO_GENERIC,
            _ => TextKey.CARDIO_GENERIC,
        });
    }
}
