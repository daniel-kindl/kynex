namespace Kynex.App.Text;

/// <summary>The keys of the string resources that code reads. Views refer to their keys directly.</summary>
internal static class TextKey
{
    /// <summary>A weight in kilograms. {0} is the number.</summary>
    internal const string WEIGHT_KILOGRAMS = "WeightKilograms";

    /// <summary>A weight in pounds. {0} is the number.</summary>
    internal const string WEIGHT_POUNDS = "WeightPounds";

    /// <summary>A distance in kilometres. {0} is the number.</summary>
    internal const string DISTANCE_KILOMETRES = "DistanceKilometres";

    /// <summary>A distance in miles. {0} is the number.</summary>
    internal const string DISTANCE_MILES = "DistanceMiles";

    /// <summary>The text for a value that was not recorded. Kynex never shows 0 in its place.</summary>
    internal const string VALUE_ABSENT = "ValueAbsent";

    /// <summary>The number of exercises and sets of a session. {0} is exercises, {1} is sets.</summary>
    internal const string SESSION_SIZE = "SessionSize";

    /// <summary>The number of exercises of a routine. {0} is the number.</summary>
    internal const string ROUTINE_SIZE = "RoutineSize";

    /// <summary>The open workout on Home. {0} is the start time, {1} is the size.</summary>
    internal const string OPEN_WORKOUT = "OpenWorkout";

    /// <summary>The accessible name of a History row. {0} date, {1} time, {2} duration, {3} size.</summary>
    internal const string HISTORY_ROW = "HistoryRow";

    /// <summary>The status when the store could not read.</summary>
    internal const string STATUS_READ_FAILED = "StatusReadFailed";

    /// <summary>The status when the store could not save a change. The typed values stay.</summary>
    internal const string STATUS_SAVE_FAILED = "StatusSaveFailed";
}
