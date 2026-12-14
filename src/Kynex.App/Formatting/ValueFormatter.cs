using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Formatting;

/// <summary>
/// Shows values in the display units with the number format of the locale, and reads typed values back to the
/// canonical units (R-040, P-001). The store keeps the canonical value, so a unit change never changes data.
/// </summary>
/// <param name="text">The visible text.</param>
/// <param name="culture">The locale for numbers and times.</param>
internal sealed class ValueFormatter(ITextSource text, CultureInfo culture)
{
    private const decimal METRES_PER_KILOMETRE = 1000m;
    private const decimal METRES_PER_MILE = 1609.344m;
    private const string NUMBER = "0.##";
    private const NumberStyles TYPED_NUMBER = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
    private static readonly string[] s_timeFormats = ["HH:mm", "H:mm"];

    /// <summary>Shows a weight with its unit.</summary>
    /// <param name="weight">The weight, or null when it was not recorded.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>For example "102.5 kg", or the absent text.</returns>
    public string Weight(Weight? weight, WeightUnit unit)
    {
        return weight is null
            ? text.Get(TextKey.VALUE_ABSENT)
            : Format(unit == WeightUnit.Pounds ? TextKey.WEIGHT_POUNDS : TextKey.WEIGHT_KILOGRAMS, WeightNumber(weight, unit));
    }

    /// <summary>Shows the number of a weight in a unit, for an input field.</summary>
    /// <param name="weight">The weight.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>For example "102.5".</returns>
    public string WeightNumber(Weight weight, WeightUnit unit)
    {
        ArgumentNullException.ThrowIfNull(weight);
        return Number(unit == WeightUnit.Pounds ? weight.Pounds : weight.Kilograms);
    }

    /// <summary>Reads a typed weight in a unit.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="unit">The display unit of the text.</param>
    /// <param name="weight">The weight in the canonical unit, or null when the text is not a valid weight.</param>
    /// <returns>True when the text is a valid weight.</returns>
    public bool TryParseWeight(string? typed, WeightUnit unit, [NotNullWhen(true)] out Weight? weight)
    {
        weight = null;
        return TryParseDecimal(typed, out decimal value)
            && (unit == WeightUnit.Pounds
                ? Core.Training.Weight.TryFromPounds(value, out weight)
                : Core.Training.Weight.TryFromKilograms(value, out weight));
    }

    /// <summary>Shows a distance with its unit.</summary>
    /// <param name="distance">The distance, or null when it was not recorded.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>For example "5.23 km", or the absent text.</returns>
    public string Distance(Distance? distance, DistanceUnit unit)
    {
        return distance is null
            ? text.Get(TextKey.VALUE_ABSENT)
            : Format(unit == DistanceUnit.Miles ? TextKey.DISTANCE_MILES : TextKey.DISTANCE_KILOMETRES, DistanceNumber(distance, unit));
    }

    /// <summary>Shows the number of a distance in a unit, for an input field.</summary>
    /// <param name="distance">The distance.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>For example "5.23".</returns>
    public string DistanceNumber(Distance distance, DistanceUnit unit)
    {
        ArgumentNullException.ThrowIfNull(distance);
        return Number(distance.Metres / MetresPer(unit));
    }

    /// <summary>Reads a typed distance in a unit and rounds it to whole metres.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="unit">The display unit of the text.</param>
    /// <param name="distance">The distance, or null when the text is not a valid distance.</param>
    /// <returns>True when the text is a valid distance.</returns>
    public bool TryParseDistance(string? typed, DistanceUnit unit, [NotNullWhen(true)] out Distance? distance)
    {
        distance = null;
        return TryParseDecimal(typed, out decimal value)
            && value <= int.MaxValue / METRES_PER_MILE
            && Core.Training.Distance.TryFromMetres((int)decimal.Round(value * MetresPer(unit), MidpointRounding.AwayFromZero), out distance);
    }

    /// <summary>Reads a typed whole number, such as repetitions or a resistance level.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="value">The number.</param>
    /// <returns>True when the text is a whole number of zero or more.</returns>
    public bool TryParseCount(string? typed, out int value)
    {
        return int.TryParse(typed, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out value) && value >= 0;
    }

    /// <summary>Shows a duration as m:ss, or h:mm:ss from one hour. A negative duration shows as zero.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns>For example "1:05" or "1:02:05".</returns>
    public string Duration(TimeSpan duration)
    {
        TimeSpan value = duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
        return value.TotalHours >= 1
            ? string.Create(culture, $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}")
            : string.Create(culture, $"{value.Minutes}:{value.Seconds:00}");
    }

    /// <summary>Shows a duration as h:mm:ss, also below one hour. A negative duration shows as zero.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns>For example "0:20:00" or "1:05:00".</returns>
    public string DurationWithHours(TimeSpan duration)
    {
        TimeSpan value = duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
        return string.Create(culture, $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}");
    }

    /// <summary>Reads a typed duration: whole seconds, m:ss or h:mm:ss.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="duration">The duration.</param>
    /// <returns>True when the text is a valid duration of zero or more.</returns>
    public bool TryParseDuration(string? typed, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        string[] parts = (typed ?? string.Empty).Trim().Split(':');
        if (parts.Length > 3)
        {
            return false;
        }

        int total = 0;
        for (int index = 0; index < parts.Length; index++)
        {
            if (!int.TryParse(parts[index], NumberStyles.None, culture, out int value) || (index > 0 && value > 59) || total > 86_400)
            {
                return false;
            }

            total = (total * 60) + value;
        }

        duration = TimeSpan.FromSeconds(total);
        return true;
    }

    /// <summary>Reads a typed date in the short date format of the locale, as <see cref="Date(DateOnly)"/> shows it.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="date">The date.</param>
    /// <returns>True when the text is a valid date.</returns>
    public bool TryParseDate(string? typed, out DateOnly date)
    {
        return DateOnly.TryParseExact(typed?.Trim(), "d", culture, DateTimeStyles.None, out date);
    }

    /// <summary>Reads a typed time of day in 24-hour time (P-001), such as "18:30" or "7:05".</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="time">The time of day.</param>
    /// <returns>True when the text is a valid time of day.</returns>
    public static bool TryParseTimeOfDay(string? typed, out TimeOnly time)
    {
        return TimeOnly.TryParseExact(typed?.Trim(), s_timeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
    }

    /// <summary>
    /// Reads a typed time for a reminder: a clock time from 00:00 to 23:59, such as "18:30" or "7:05". Unlike
    /// <see cref="TryParseTimeOfDay(string?, out TimeOnly)"/>, it refuses an hour of 24, because the reminder would save 00:00 and
    /// the text of the field says 23:59 at most.
    /// </summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="time">The time of day.</param>
    /// <returns>True when the text is a clock time from 00:00 to 23:59.</returns>
    public static bool TryParseReminderTime(string? typed, out TimeOnly time)
    {
        if (TryParseTimeOfDay(typed, out time)
            && int.TryParse(typed?.Trim().Split(':')[0], NumberStyles.None, CultureInfo.InvariantCulture, out int hour)
            && hour <= 23)
        {
            return true;
        }

        time = TimeOnly.MinValue;
        return false;
    }

    /// <summary>Reads a typed decimal number of zero or more.</summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="value">The number.</param>
    /// <returns>True when the text is a number.</returns>
    public bool TryParseNumber(string? typed, out decimal value)
    {
        return TryParseDecimal(typed, out value);
    }

    /// <summary>
    /// Reads a typed decimal with the separator of the locale, or with a dot. The numeric keyboard of Android offers a dot
    /// whatever the locale is, so a locale with a comma accepts both.
    /// </summary>
    /// <param name="typed">The typed text.</param>
    /// <param name="value">The number.</param>
    /// <returns>True when the text is a number.</returns>
    private bool TryParseDecimal(string? typed, out decimal value)
    {
        return decimal.TryParse(typed, TYPED_NUMBER, culture, out value)
            || decimal.TryParse(typed, TYPED_NUMBER, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Shows a decimal number with at most two decimals, for an input field.</summary>
    /// <param name="value">The number.</param>
    /// <returns>For example "102.5".</returns>
    public string Number(decimal value)
    {
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero).ToString(NUMBER, culture);
    }

    /// <summary>Shows the values of a set in the form of its exercise.</summary>
    /// <param name="measurement">The values.</param>
    /// <param name="unit">The weight unit.</param>
    /// <returns>For example "100 kg × 5".</returns>
    public string SetValues(SetMeasurement measurement, WeightUnit unit)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        string reps = measurement.Repetitions is { } repetitions ? Count(repetitions.Count) : string.Empty;
        string time = measurement.Duration is { } duration ? Duration(duration.ToTimeSpan()) : string.Empty;
        string weight = Weight(measurement.Weight, unit);
        return measurement.Form switch
        {
            MeasurementForm.WeightAndReps => Format(TextKey.SET_WEIGHT_REPS, weight, reps),
            MeasurementForm.AssistedReps => Format(TextKey.SET_ASSISTED, weight, reps),
            MeasurementForm.Bodyweight when measurement.Weight is { Kilograms: > 0m } => Format(TextKey.SET_BODYWEIGHT_LOAD, weight, reps),
            MeasurementForm.Bodyweight => Format(TextKey.SET_BODYWEIGHT, reps),
            MeasurementForm.Reps => Format(measurement.Repetitions?.Count == 1 ? TextKey.SET_REPS_ONE : TextKey.SET_REPS, reps),
            MeasurementForm.Duration => Format(TextKey.SET_DURATION, time),
            MeasurementForm.WeightAndDuration => Format(TextKey.SET_WEIGHT_DURATION, weight, time),
            _ => Format(TextKey.VALUE_ABSENT),
        };
    }

    /// <summary>Shows a whole number with the group separator of the locale.</summary>
    /// <param name="count">The number.</param>
    /// <returns>For example "1,200".</returns>
    public string Count(int count)
    {
        return count.ToString("N0", culture);
    }

    /// <summary>Shows the time of day of an instant in 24-hour time (P-001).</summary>
    /// <param name="instant">The instant.</param>
    /// <param name="zone">The local time zone.</param>
    /// <returns>For example "18:07".</returns>
    public string TimeOfDay(DateTimeOffset instant, TimeZoneInfo zone)
    {
        return TimeZoneInfo.ConvertTime(instant, zone).ToString("HH:mm", culture);
    }

    /// <summary>Shows the time of day of a local time in 24-hour time (P-001). The offset of the value is kept.</summary>
    /// <param name="local">The local time, with its UTC offset.</param>
    /// <returns>For example "18:07".</returns>
    public string TimeOfDay(DateTimeOffset local)
    {
        return local.ToString("HH:mm", culture);
    }

    /// <summary>Shows a date in the short date format of the locale.</summary>
    /// <param name="date">The date.</param>
    /// <returns>For example "12/5/2026".</returns>
    public string Date(DateOnly date)
    {
        return date.ToString("d", culture);
    }

    /// <summary>
    /// Shows a date as day and abbreviated month, for a chart or a record. The year shows only when it is not the year of
    /// today, so the date stays short and still has no doubt.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <param name="today">The local date of today.</param>
    /// <returns>For example "5 Dec", or "5 Dec 2025" in an earlier year.</returns>
    public string ShortDate(DateOnly date, DateOnly today)
    {
        return date.ToString(date.Year == today.Year ? "d MMM" : "d MMM yyyy", culture);
    }

    /// <summary>Shows a date in the long date format of the locale, for a heading.</summary>
    /// <param name="date">The date.</param>
    /// <returns>For example "Saturday, December 5, 2026".</returns>
    public string LongDate(DateOnly date)
    {
        return date.ToString("D", culture);
    }

    /// <summary>Shows the date of an instant in the short date format of the locale.</summary>
    /// <param name="instant">The instant.</param>
    /// <param name="zone">The local time zone.</param>
    /// <returns>For example "12/5/2026".</returns>
    public string Date(DateTimeOffset instant, TimeZoneInfo zone)
    {
        return TimeZoneInfo.ConvertTime(instant, zone).ToString("d", culture);
    }

    /// <summary>Shows a time of the day in 24-hour time (P-001), for example the time of a reminder.</summary>
    /// <param name="time">The time of the day.</param>
    /// <returns>For example "07:05".</returns>
    public string TimeOfDay(TimeOnly time)
    {
        return time.ToString("HH:mm", culture);
    }

    /// <summary>Gets the first day of the week in the locale. The weekly schedule starts on it.</summary>
    public DayOfWeek FirstDayOfWeek => culture.DateTimeFormat.FirstDayOfWeek;

    /// <summary>Shows the name of a weekday in the locale.</summary>
    /// <param name="day">The weekday.</param>
    /// <returns>For example "Monday".</returns>
    public string DayName(DayOfWeek day)
    {
        return culture.DateTimeFormat.GetDayName(day);
    }

    /// <summary>Formats the text of a key with values in the locale.</summary>
    /// <param name="key">A <see cref="TextKey"/> value with placeholders.</param>
    /// <param name="values">The values.</param>
    /// <returns>The text.</returns>
    public string Format(string key, params object[] values)
    {
        return string.Format(culture, text.Get(key), values);
    }

    /// <summary>Gets the name that the UI shows for a catalog exercise (AC-040).</summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The name from the string resource of its built-in key, else the name of the exercise.</returns>
    public string ExerciseName(ExerciseDefinition exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return ExerciseName(exercise.BuiltInKey, exercise.Name);
    }

    /// <summary>Gets the name that the UI shows for the exercise of a workout.</summary>
    /// <param name="exercise">The exercise as the workout recorded it.</param>
    /// <returns>The name from the string resource of its built-in key, else the recorded name.</returns>
    public string ExerciseName(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return ExerciseName(exercise.BuiltInKey, exercise.Name);
    }

    /// <summary>Gets the name that the UI shows for the exercise of a recorded activity.</summary>
    /// <param name="activity">The activity.</param>
    /// <returns>The name, or null for a cardio activity, which has no exercise.</returns>
    public string? ExerciseName(SessionActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.Exercise is { } exercise ? ExerciseName(exercise.BuiltInKey, exercise.Name) : null;
    }

    /// <summary>Tells whether a name contains a search text, ignoring case, in the locale.</summary>
    /// <param name="name">The name.</param>
    /// <param name="query">The text to find.</param>
    /// <returns>True when the name contains the text.</returns>
    public bool NameContains(string name, string query)
    {
        return culture.CompareInfo.IndexOf(name, query, CompareOptions.IgnoreCase) >= 0;
    }

    /// <summary>Compares two names for order in the locale, ignoring case.</summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <returns>A negative number when the first name comes first, zero when they are equal, else a positive number.</returns>
    public int CompareNames(string left, string right)
    {
        return culture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase);
    }

    /// <summary>
    /// Gets the shown name of an exercise. A built-in exercise has its name in a string resource that its key selects. The
    /// stored name is English and never changes. The UI shows it when no resource has the key.
    /// </summary>
    /// <param name="builtInKey">The stable key of a built-in exercise, or null for a custom exercise.</param>
    /// <param name="name">The stored name.</param>
    /// <returns>The shown name.</returns>
    private string ExerciseName(string? builtInKey, string name)
    {
        return builtInKey is not null && text.TryGet(TextKey.ExerciseName(builtInKey), out string? shown) && !string.IsNullOrWhiteSpace(shown)
            ? shown
            : name;
    }

    private static decimal MetresPer(DistanceUnit unit)
    {
        return unit == DistanceUnit.Miles ? METRES_PER_MILE : METRES_PER_KILOMETRE;
    }

}
