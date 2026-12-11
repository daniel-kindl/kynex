using System;
using System.Globalization;
using Kynex.App.Formatting;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Formatting;

/// <summary>R-040 and P-001: values show in the display unit with the number format of the locale.</summary>
public sealed class ValueFormatterTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");

    [Fact]
    public void AWeightShowsInKilogramsWithTheDecimalSeparatorOfTheLocale()
    {
        Weight weight = Kilograms(102.5m);

        Assert.Equal("102.5 kg", Formatter(English).Weight(weight, WeightUnit.Kilograms));
        Assert.Equal("102,5 kg", Formatter(Czech).Weight(weight, WeightUnit.Kilograms));
    }

    [Fact]
    public void AWeightShowsInPoundsWithAtMostTwoDecimals()
    {
        Assert.Equal("220.46 lb", Formatter(English).Weight(Kilograms(100m), WeightUnit.Pounds));
    }

    [Fact]
    public void AWeightEnteredInPoundsShowsTheSamePounds()
    {
        Assert.True(Weight.TryFromPounds(225m, out Weight? weight));

        Assert.Equal("225 lb", Formatter(English).Weight(weight, WeightUnit.Pounds));
        Assert.Equal("225", Formatter(English).WeightNumber(weight, WeightUnit.Pounds));
    }

    [Fact]
    public void AnAbsentValueShowsTheAbsentText()
    {
        Assert.Equal("Not recorded", Formatter(English).Weight(weight: null, WeightUnit.Kilograms));
        Assert.Equal("Not recorded", Formatter(English).Distance(distance: null, DistanceUnit.Kilometres));
    }

    [Fact]
    public void TypedPoundsBecomeTheExactCanonicalKilograms()
    {
        Assert.True(Formatter(English).TryParseWeight("225", WeightUnit.Pounds, out Weight? weight));

        Assert.Equal(225m * 0.45359237m, weight.Kilograms);
    }

    [Fact]
    public void TypedKilogramsUseTheDecimalSeparatorOfTheLocale()
    {
        Assert.True(Formatter(Czech).TryParseWeight("102,5", WeightUnit.Kilograms, out Weight? weight));

        Assert.Equal(102.5m, weight.Kilograms);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1001")]
    [InlineData("1,000")]
    public void AnInvalidTypedWeightIsRefused(string text)
    {
        Assert.False(Formatter(English).TryParseWeight(text, WeightUnit.Kilograms, out _));
    }

    [Fact]
    public void ADistanceShowsInKilometresOrMiles()
    {
        Assert.True(Distance.TryFromMetres(5230, out Distance? distance));

        Assert.Equal("5.23 km", Formatter(English).Distance(distance, DistanceUnit.Kilometres));
        Assert.Equal("3.25 mi", Formatter(English).Distance(distance, DistanceUnit.Miles));
        Assert.Equal("5,23 km", Formatter(Czech).Distance(distance, DistanceUnit.Kilometres));
    }

    [Fact]
    public void TypedMilesBecomeWholeMetres()
    {
        Assert.True(Formatter(English).TryParseDistance("3.1", DistanceUnit.Miles, out Distance? distance));

        Assert.Equal(4989, distance.Metres);
    }

    [Fact]
    public void TypedKilometresBecomeWholeMetres()
    {
        Assert.True(Formatter(English).TryParseDistance("5.23", DistanceUnit.Kilometres, out Distance? distance));

        Assert.Equal(5230, distance.Metres);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("-1")]
    public void AnInvalidTypedDistanceIsRefused(string text)
    {
        Assert.False(Formatter(English).TryParseDistance(text, DistanceUnit.Kilometres, out _));
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(65, "1:05")]
    [InlineData(600, "10:00")]
    [InlineData(3725, "1:02:05")]
    public void ADurationShowsMinutesAndSecondsAndHoursWhenNeeded(int seconds, string expected)
    {
        Assert.Equal(expected, Formatter(English).Duration(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void ANegativeDurationShowsAsZero()
    {
        Assert.Equal("0:00", Formatter(English).Duration(TimeSpan.FromSeconds(-3)));
    }

    [Fact]
    public void ACountUsesTheLocale()
    {
        Assert.Equal("1,200", Formatter(English).Count(1200));
        Assert.Equal("1 200", Formatter(Czech).Count(1200));
    }

    [Fact]
    public void ATimeOfDayUsesTwentyFourHours()
    {
        DateTimeOffset instant = new(2026, 12, 5, 18, 7, 0, TimeSpan.Zero);

        Assert.Equal("18:07", Formatter(English).TimeOfDay(instant, TimeZoneInfo.Utc));
    }

    [Fact]
    public void ATimeOfTheDayAndADateOfTheScheduleUseTheLocale()
    {
        Assert.Equal("07:05", Formatter(English).TimeOfDay(new TimeOnly(7, 5)));
        Assert.Equal("18:30", Formatter(Czech).TimeOfDay(new TimeOnly(18, 30)));
        Assert.Equal("12/7/2026", Formatter(English).Date(new DateOnly(2026, 12, 7)));
        Assert.Equal("07.12.2026", Formatter(Czech).Date(new DateOnly(2026, 12, 7)));
    }

    [Fact]
    public void AWeekdayShowsItsNameInTheLocaleAndTheWeekStartsOnTheFirstDayOfTheLocale()
    {
        Assert.Equal("Monday", Formatter(English).DayName(DayOfWeek.Monday));
        Assert.Equal("pondělí", Formatter(Czech).DayName(DayOfWeek.Monday));
        Assert.Equal(DayOfWeek.Sunday, Formatter(English).FirstDayOfWeek);
        Assert.Equal(DayOfWeek.Monday, Formatter(Czech).FirstDayOfWeek);
    }

    [Theory]
    [InlineData("18:30", 18, 30)]
    [InlineData("7:05", 7, 5)]
    [InlineData(" 00:00 ", 0, 0)]
    [InlineData("23:59", 23, 59)]
    public void ATypedTimeOfTheDayIsHoursAndMinutes(string text, int hour, int minute)
    {
        Assert.True(ValueFormatter.TryParseTimeOfDay(text, out TimeOnly time));

        Assert.Equal(new TimeOnly(hour, minute), time);
    }

    [Theory]
    [InlineData("")]
    [InlineData("18")]
    [InlineData("18:60")]
    [InlineData("18:5")]
    [InlineData("18:30:15")]
    [InlineData("-1:30")]
    [InlineData("six")]
    public void ATypedTimeOfTheDayThatIsNotAWholeMinuteOfTheDayIsRefused(string text)
    {
        Assert.False(ValueFormatter.TryParseTimeOfDay(text, out _));
    }

    [Theory]
    [InlineData("18:30", 18, 30)]
    [InlineData("7:05", 7, 5)]
    [InlineData("00:00", 0, 0)]
    [InlineData("23:59", 23, 59)]
    public void ATypedReminderTimeIsAClockTimeFrom0000To2359(string text, int hour, int minute)
    {
        Assert.True(ValueFormatter.TryParseReminderTime(text, out TimeOnly time));

        Assert.Equal(new TimeOnly(hour, minute), time);
    }

    [Theory]
    [InlineData("24:00")]
    [InlineData("24:30")]
    [InlineData("")]
    [InlineData("18:60")]
    [InlineData("six")]
    public void ATypedReminderTimeOf24HoursOrNotATimeIsRefused(string text)
    {
        Assert.False(ValueFormatter.TryParseReminderTime(text, out _));
    }

    [Theory]
    [InlineData("90", 90)]
    [InlineData("1:30", 90)]
    [InlineData(" 0:05 ", 5)]
    [InlineData("1:02:05", 3725)]
    public void ATypedDurationIsSecondsOrMinutesAndSeconds(string text, int seconds)
    {
        Assert.True(Formatter(English).TryParseDuration(text, out TimeSpan duration));

        Assert.Equal(TimeSpan.FromSeconds(seconds), duration);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1:60")]
    [InlineData("-5")]
    [InlineData("a:10")]
    public void AnInvalidTypedDurationIsRefused(string text)
    {
        Assert.False(Formatter(English).TryParseDuration(text, out _));
    }

    [Fact]
    public void ASetShowsItsValuesInTheFormOfItsExercise()
    {
        ValueFormatter formatter = Formatter(English);

        Assert.Equal("100 kg × 5", formatter.SetValues(Set(MeasurementForm.WeightAndReps, 100m, 5, seconds: null), WeightUnit.Kilograms));
        Assert.Equal("[SetReps]", formatter.SetValues(Set(MeasurementForm.Reps, weight: null, 12, seconds: null), WeightUnit.Kilograms));
        Assert.Equal("[SetRepsOne]", formatter.SetValues(Set(MeasurementForm.Reps, weight: null, 1, seconds: null), WeightUnit.Kilograms));
        Assert.Equal("[SetDuration]", formatter.SetValues(Set(MeasurementForm.Duration, weight: null, reps: null, 60), WeightUnit.Kilograms));
    }

    private static SetMeasurement Set(MeasurementForm form, decimal? weight, int? reps, int? seconds)
    {
        Weight? w = null;
        Repetitions? r = null;
        Duration? d = null;
        Assert.True(weight is null || Weight.TryFromKilograms(weight.Value, out w));
        Assert.True(reps is null || Repetitions.TryFromCount(reps.Value, out r));
        Assert.True(seconds is null || Duration.TryFromSeconds(seconds.Value, out d));
        Assert.True(SetMeasurement.TryCreate(form, w, r, d, out SetMeasurement? measurement));
        return measurement;
    }

    [Theory]
    [InlineData("en-US", "3.1")]
    [InlineData("cs-CZ", "3,1")]
    [InlineData("cs-CZ", "3.1")]
    [InlineData("en-comma", "3.1")]
    [InlineData("en-comma", "3,1")]
    public void ADecimalValueAcceptsTheSeparatorOfTheLocaleAndTheDotOfTheKeyboard(string locale, string typed)
    {
        ValueFormatter formatter = Formatter(string.Equals(locale, "en-comma", StringComparison.Ordinal) ? EnglishWithComma() : CultureInfo.GetCultureInfo(locale));

        Assert.True(formatter.TryParseDistance(typed, DistanceUnit.Kilometres, out Distance? distance));
        Assert.Equal(3100m, distance.Metres);
        Assert.True(formatter.TryParseWeight(typed, WeightUnit.Kilograms, out Weight? weight));
        Assert.Equal(3.1m, weight.Kilograms);
        Assert.True(formatter.TryParseNumber(typed, out decimal number));
        Assert.Equal(3.1m, number);
    }

    [Fact]
    public void AGroupSeparatorIsNotADecimalSeparator()
    {
        Assert.False(Formatter(English).TryParseNumber("1,000", out _));
        Assert.False(Formatter(English).TryParseNumber("3,1", out _));
        Assert.True(Formatter(Czech).TryParseNumber("1.000", out decimal one));
        Assert.Equal(1m, one);
        Assert.False(Formatter(Czech).TryParseNumber("1.000.5", out _));
    }

    private static CultureInfo EnglishWithComma()
    {
        CultureInfo culture = (CultureInfo)English.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NumberGroupSeparator = " ";
        return culture;
    }

    private static ValueFormatter Formatter(CultureInfo culture)
    {
        return new ValueFormatter(new FakeText(), culture);
    }

    private static Weight Kilograms(decimal value)
    {
        Assert.True(Weight.TryFromKilograms(value, out Weight? weight));
        return weight;
    }
}
