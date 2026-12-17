using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Backup;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using static Kynex.Infrastructure.Backup.JsonValues;

namespace Kynex.Infrastructure.Backup;

/// <summary>The JSON of a completed workout: one line of the workouts entry.</summary>
internal static class WorkoutJson
{
    private const int ENTRY_FIELDS = 6;

    /// <summary>Writes a completed workout as one JSON object.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="workout">The workout.</param>
    /// <param name="withRevision">False to leave out the revision, for the content that a merge compares.</param>
    public static void WriteWorkout(Utf8JsonWriter writer, BackupWorkout workout, bool withRevision)
    {
        WorkoutSession session = workout.Session;
        writer.WriteStartObject();
        WriteId(writer, "id", session.Id);
        if (withRevision)
        {
            writer.WriteNumber(REVISION, session.Revision);
        }

        WriteOptionalText(writer, "notes", session.Notes);
        WriteOptionalNumber(writer, "offset", session.UtcOffset is { } offset ? (long)offset.TotalMinutes : null);
        writer.WriteStartArray("periods");
        foreach (ActivePeriod period in session.ActivePeriods)
        {
            writer.WriteStartObject();
            WriteInstant(writer, "start", period.Start);
            WriteOptionalInstant(writer, "end", period.End);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("activities");
        foreach (SessionActivity activity in session.Activities)
        {
            WriteActivity(writer, activity);
        }

        writer.WriteEndArray();
        WriteZoneViews(writer, workout.Zones);
        WriteLedger(writer, workout.HeartRate);
        writer.WriteEndObject();
    }

    /// <summary>Reads a completed workout.</summary>
    /// <param name="element">The JSON object.</param>
    /// <param name="sensors">The sensors of the file by address. Each sensor of the ledger must be one of them.</param>
    /// <param name="maximumEntries">The largest number of ledger entries.</param>
    /// <returns>The workout.</returns>
    /// <exception cref="InvalidDataException">A value is not valid, or the ledger names a sensor that the file does not have.</exception>
    /// <exception cref="BackupException">The ledger has more entries than the limit.</exception>
    public static BackupWorkout ReadWorkout(JsonElement element, IReadOnlyDictionary<string, HeartRateSensor> sensors, int maximumEntries)
    {
        TimeSpan? offset = OptionalInt(element, "offset") is { } minutes ? TimeSpan.FromMinutes(minutes) : null;
        SessionMetadata metadata = new(Long(element, REVISION), OptionalText(element, "notes"), offset);
        List<ActivePeriod> periods = Array(element, "periods").ConvertAll(static period => new ActivePeriod(Instant(period, "start"), OptionalInstant(period, "end")));
        List<SessionActivity> activities = Array(element, "activities").ConvertAll(ReadActivity);
        WorkoutSession session = WorkoutSession.Restore(Id(element, "id"), WorkoutSessionState.Completed, periods, activities, rest: null, metadata);
        List<JsonElement> entries = Array(element, "heartRate");
        if (entries.Count > maximumEntries)
        {
            throw new BackupException(BackupFailure.TooLarge, "A backup workout has more heart rate entries than the limit.");
        }

        List<SessionZoneView> zones = Array(element, "zones").ConvertAll(ReadZoneView);
        HashSet<int> revisions = [];
        return zones.TrueForAll(view => revisions.Add(view.Revision) && view.Revision >= 0)
            ? new BackupWorkout(session, entries.ConvertAll(entry => ReadEntry(entry, sensors)), zones)
            : throw new InvalidDataException("A backup workout has a zone view revision that is not valid.");
    }

    private static void WriteActivity(Utf8JsonWriter writer, SessionActivity activity)
    {
        writer.WriteStartObject();
        WriteId(writer, "id", activity.Id);
        if (activity.Cardio is { } cardio)
        {
            WriteCardio(writer, cardio);
            WriteOptionalInstant(writer, "start", activity.CardioPeriod?.Start);
            WriteOptionalInstant(writer, "end", activity.CardioPeriod?.End);
            writer.WriteEndObject();
            return;
        }

        WriteSnapshot(writer, activity.Exercise!);
        WriteOptionalSeconds(writer, "rest", activity.RoutineRest);
        writer.WriteStartArray("sets");
        foreach (WorkingSet set in activity.Sets)
        {
            writer.WriteStartObject();
            WriteId(writer, "id", set.Id);
            WriteInstant(writer, "completed", set.CompletedAt);
            writer.WriteBoolean("warmup", set.IsWarmup);
            if (set.InitialRest is { } rest)
            {
                WriteOptionalSeconds(writer, "restSeconds", rest);
            }
            WriteMeasurement(writer, set.Measurement);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTargets(writer, activity.Targets);
        writer.WriteEndObject();
    }

    private static SessionActivity ReadActivity(JsonElement element)
    {
        Guid id = Id(element, "id");
        if (element.TryGetProperty("cardio", out _))
        {
            DateTimeOffset? start = OptionalInstant(element, "start");
            DateTimeOffset? end = OptionalInstant(element, "end");
            ActivePeriod? period = start is { } started ? new ActivePeriod(started, end) : null;
            return end is not null && period is null
                ? throw new InvalidDataException("A backup cardio activity stops with no start.")
                : new SessionActivity(id, ReadCardio(element), period);
        }

        ExerciseSnapshot exercise = ReadSnapshot(element);
        List<WorkingSet> sets = Array(element, "sets").ConvertAll(set => new WorkingSet(Id(set, "id"), ReadMeasurement(set, exercise.Form), Instant(set, "completed"))
        {
            InitialRest = set.TryGetProperty("restSeconds", out _) ? OptionalRest(set, "restSeconds") : null,
            IsWarmup = Bool(set, "warmup"),
        });
        return new SessionActivity(id, exercise, sets, ReadTargets(element, exercise.Form), OptionalRest(element, "rest"));
    }

    private static void WriteCardio(Utf8JsonWriter writer, CardioEntry cardio)
    {
        writer.WriteStartObject("cardio");
        writer.WriteString("type", StoredCardio.ToText(cardio.Type));
        WriteOptionalNumber(writer, "distance", cardio.Distance?.Metres);
        WriteOptionalNumber(writer, "resistance", cardio.Resistance?.Level);
        WriteOptionalNumber(writer, "average", cardio.AverageHeartRate?.BeatsPerMinute);
        WriteOptionalNumber(writer, "peak", cardio.PeakHeartRate?.BeatsPerMinute);
        writer.WriteEndObject();
    }

    private static CardioEntry ReadCardio(JsonElement element)
    {
        JsonElement cardio = Property(element, "cardio");
        Distance? distance = null;
        Resistance? resistance = null;
        HeartRateBpm? average = null;
        HeartRateBpm? peak = null;
        bool valid =
            (OptionalInt(cardio, "distance") is not { } metres || Distance.TryFromMetres(metres, out distance))
            && (OptionalInt(cardio, "resistance") is not { } level || Resistance.TryFromLevel(level, out resistance))
            && (OptionalInt(cardio, "average") is not { } averageBpm || HeartRateBpm.TryFromBeatsPerMinute(averageBpm, out average))
            && (OptionalInt(cardio, "peak") is not { } peakBpm || HeartRateBpm.TryFromBeatsPerMinute(peakBpm, out peak));
        return valid
            ? new CardioEntry(StoredCardio.ToType(Text(cardio, "type")), distance, resistance, average, peak)
            : throw new InvalidDataException("A backup cardio value is not valid.");
    }

    private static void WriteZoneViews(Utf8JsonWriter writer, IReadOnlyList<SessionZoneView> views)
    {
        writer.WriteStartArray("zones");
        foreach (SessionZoneView view in views.OrderBy(static view => view.Revision))
        {
            writer.WriteStartObject();
            writer.WriteNumber(REVISION, view.Revision);
            writer.WriteString("source", ZoneRows.ToText(view.Zones.Source));
            WriteOptionalNumber(writer, "maximum", view.Zones.MaximumBpm);
            writer.WriteStartArray("boundaries");
            foreach (int boundary in view.Zones.Boundaries)
            {
                writer.WriteNumberValue(boundary);
            }

            writer.WriteEndArray();
            WriteInstant(writer, "created", view.CreatedAt);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static SessionZoneView ReadZoneView(JsonElement element)
    {
        List<int> boundaries = Array(element, "boundaries").ConvertAll(static boundary => boundary.GetInt32());
        return ZoneSnapshot.TryRestore(ZoneRows.ToSource(Text(element, "source")), OptionalInt(element, "maximum"), boundaries, out ZoneSnapshot? zones)
            ? new SessionZoneView(Int(element, REVISION), zones, Instant(element, "created"))
            : throw new InvalidDataException("A backup zone view is not valid.");
    }

    /// <summary>Writes the ledger. Each entry is an array: kind, sensor address, receipt time, monotonic ticks, bpm and contact.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="ledger">The entries in the order of receipt.</param>
    private static void WriteLedger(Utf8JsonWriter writer, IReadOnlyList<HeartRateEntry> ledger)
    {
        writer.WriteStartArray("heartRate");
        foreach (HeartRateEntry entry in ledger)
        {
            writer.WriteStartArray();
            writer.WriteStringValue(HeartRateRows.ToText(entry.Kind));
            if (entry.Sensor is { } sensor)
            {
                writer.WriteStringValue(sensor.Address);
            }
            else
            {
                writer.WriteNullValue();
            }

            writer.WriteStringValue(StoredValue.ToText(entry.Receipt.Utc));
            writer.WriteNumberValue(entry.Receipt.Elapsed.Ticks);
            if (entry.BeatsPerMinute is { } beatsPerMinute)
            {
                writer.WriteNumberValue(beatsPerMinute);
            }
            else
            {
                writer.WriteNullValue();
            }

            if (entry.Contact is { } contact)
            {
                writer.WriteStringValue(HeartRateRows.ToText(contact));
            }
            else
            {
                writer.WriteNullValue();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    private static HeartRateEntry ReadEntry(JsonElement element, IReadOnlyDictionary<string, HeartRateSensor> sensors)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != ENTRY_FIELDS)
        {
            throw new InvalidDataException("A backup heart rate entry does not have its six fields.");
        }

        HeartRateEntryKind kind = HeartRateRows.ToKind(element[0].GetString() ?? string.Empty);
        HeartRateSensor? sensor = null;
        if (element[1].ValueKind != JsonValueKind.Null
            && !sensors.TryGetValue(element[1].GetString() ?? string.Empty, out sensor))
        {
            throw new InvalidDataException("A backup heart rate entry names a sensor that the file does not have.");
        }

        HeartRateReceipt receipt = new(StoredValue.ToInstant(element[2].GetString() ?? string.Empty), TimeSpan.FromTicks(element[3].GetInt64()));
        bool empty = element[4].ValueKind == JsonValueKind.Null && element[5].ValueKind == JsonValueKind.Null;
        return (kind, empty) switch
        {
            (HeartRateEntryKind.Sample, _) => HeartRateEntry.Sample(
                sensor ?? throw new InvalidDataException("A backup heart rate sample has no sensor."),
                element[4].GetInt32(),
                HeartRateRows.ToContact(element[5].GetString() ?? string.Empty),
                receipt),
            (_, true) => HeartRateEntry.Event(kind, sensor, receipt),
            _ => throw new InvalidDataException("A backup heart rate event has a value."),
        };
    }
}
