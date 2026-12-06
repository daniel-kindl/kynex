using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Text;
using Kynex.Core.HealthSync;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The sessions of other apps in History (R-032, HC-001). Each session shows on the local date of its start, in the UTC
/// offset that Health Connect stored, or in the time zone of the phone when it has none.
/// </summary>
internal static class ImportedHistory
{
    /// <summary>Reads the imported sessions by local date. With no Health Connect, there are none.</summary>
    /// <param name="context">The screen context.</param>
    /// <returns>The rows of each local date, the newest start first.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public static async Task<IReadOnlyDictionary<DateOnly, IReadOnlyList<ImportedHistoryItem>>> ReadAsync(ScreenContext context)
    {
        if (context.Services.HealthConnect is not { } healthConnect)
        {
            return new Dictionary<DateOnly, IReadOnlyList<ImportedHistoryItem>>();
        }

        IReadOnlyList<ImportedSession> sessions = await healthConnect.Store.ListImportedAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        return sessions
            .Select(session => (Start: LocalStart(session, context.TimeZone), Session: session))
            .GroupBy(static pair => DateOnly.FromDateTime(pair.Start.DateTime))
            .ToDictionary(
                static day => day.Key,
                day => (IReadOnlyList<ImportedHistoryItem>)[.. day.OrderByDescending(static pair => pair.Session.Time.Start).Select(pair => ToItem(context, pair.Session, pair.Start))]);
    }

    private static DateTimeOffset LocalStart(ImportedSession session, TimeZoneInfo fallback)
    {
        return session.UtcOffset is { } offset ? session.Time.Start.ToOffset(offset) : TimeZoneInfo.ConvertTime(session.Time.Start, fallback);
    }

    private static ImportedHistoryItem ToItem(ScreenContext context, ImportedSession session, DateTimeOffset start)
    {
        ValueFormatter formatter = context.Formatter;
        DateTimeOffset end = session.Time.End.ToOffset(start.Offset);
        string range = formatter.Format(TextKey.TIME_RANGE, formatter.TimeOfDay(start), formatter.TimeOfDay(end));
        string times = end.Date > start.Date ? formatter.Format(TextKey.TIME_NEXT_DAY, range) : range;
        string kind = formatter.Format(KindKey(session.ExerciseType));
        string duration = formatter.Duration(session.Time.End - session.Time.Start);
        string source = string.IsNullOrWhiteSpace(session.AppLabel)
            ? formatter.Format(TextKey.HISTORY_IMPORTED_FROM_UNKNOWN)
            : formatter.Format(TextKey.HISTORY_IMPORTED_FROM, session.AppLabel);
        string date = formatter.Date(DateOnly.FromDateTime(start.DateTime));
        return new ImportedHistoryItem(times, kind, duration, source, formatter.Format(TextKey.HISTORY_IMPORTED_ROW, date, times, kind, duration, source));
    }

    private static string KindKey(HealthExerciseType type)
    {
        return type switch
        {
            HealthExerciseType.StrengthTraining => TextKey.HEALTH_TYPE_STRENGTH,
            HealthExerciseType.StationaryBiking => TextKey.HEALTH_TYPE_STATIONARY_BIKING,
            HealthExerciseType.TreadmillRunning => TextKey.HEALTH_TYPE_TREADMILL,
            HealthExerciseType.Walking => TextKey.HEALTH_TYPE_WALKING,
            HealthExerciseType.Biking => TextKey.HEALTH_TYPE_BIKING,
            HealthExerciseType.Running => TextKey.HEALTH_TYPE_RUNNING,
            HealthExerciseType.OtherWorkout => TextKey.HEALTH_TYPE_OTHER,
            _ => TextKey.HEALTH_TYPE_OTHER,
        };
    }
}
