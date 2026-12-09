using System;
using System.Globalization;
using System.IO;
using Kynex.Core.Progress;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the stored heart rate summaries in the transaction of a session unit (#101).</summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class HeartRateSummaryRows(Func<SqliteCommand> createCommand)
{
    private const int ZONES = 5;

    /// <summary>Finds the summary of a workout for its revisions now.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="sessionRevision">The revision of the workout.</param>
    /// <param name="zoneRevision">The revision of the newest zone view, or -1.</param>
    /// <returns>The summary, or null when the store has none for these revisions.</returns>
    /// <exception cref="InvalidDataException">The row has values that are not valid.</exception>
    public HeartRateSummary? Find(string sessionId, long sessionRevision, int zoneRevision)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT eligible_ticks, covered_ticks, coverage_percent, average_bpm, peak_bpm, zone_state, "
            + "zone_1_ticks, zone_2_ticks, zone_3_ticks, zone_4_ticks, zone_5_ticks, out_of_range_ticks "
            + "FROM heart_rate_summary WHERE session_id = $session AND session_revision = $revision AND zone_revision = $zones;";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$revision", sessionRevision);
        _ = command.Parameters.AddWithValue("$zones", zoneRevision);
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        int state = reader.GetInt32(5);
        if (!Enum.IsDefined((ZoneState)state))
        {
            throw new InvalidDataException("The store has a heart rate summary with a zone state that is not valid.");
        }

        TimeSpan[] durations = new TimeSpan[ZONES];
        for (int index = 0; index < ZONES; index++)
        {
            durations[index] = TimeSpan.FromTicks(reader.GetInt64(6 + index));
        }

        return new HeartRateSummary(
            TimeSpan.FromTicks(reader.GetInt64(0)),
            TimeSpan.FromTicks(reader.GetInt64(1)),
            ToDecimal(reader.GetString(2)),
            reader.IsDBNull(3) ? null : ToDecimal(reader.GetString(3)),
            reader.IsDBNull(4) ? null : reader.GetInt32(4),
            new ZoneTimes((ZoneState)state, durations, TimeSpan.FromTicks(reader.GetInt64(11))));
    }

    /// <summary>Saves the summary of a workout in place of the one before, only while the workout has the revision.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="sessionRevision">The revision of the workout that the summary was made for.</param>
    /// <param name="zoneRevision">The revision of the zone view that the summary was made for, or -1.</param>
    /// <param name="summary">The summary.</param>
    /// <exception cref="ArgumentException">The summary does not have five zone times.</exception>
    public void Save(string sessionId, long sessionRevision, int zoneRevision, HeartRateSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (summary.Zones.Durations.Count != ZONES)
        {
            throw new ArgumentException("A heart rate summary has five zone times.", nameof(summary));
        }

        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO heart_rate_summary (session_id, session_revision, zone_revision, eligible_ticks, covered_ticks, "
            + "coverage_percent, average_bpm, peak_bpm, zone_state, zone_1_ticks, zone_2_ticks, zone_3_ticks, zone_4_ticks, "
            + "zone_5_ticks, out_of_range_ticks) "
            + "SELECT $session, $revision, $zones, $eligible, $covered, $coverage, $average, $peak, $state, $z1, $z2, $z3, $z4, $z5, $outside "
            + "WHERE EXISTS (SELECT 1 FROM workout_session WHERE id = $session AND revision = $revision) "
            + "ON CONFLICT (session_id) DO UPDATE SET session_revision = excluded.session_revision, "
            + "zone_revision = excluded.zone_revision, eligible_ticks = excluded.eligible_ticks, "
            + "covered_ticks = excluded.covered_ticks, coverage_percent = excluded.coverage_percent, "
            + "average_bpm = excluded.average_bpm, peak_bpm = excluded.peak_bpm, zone_state = excluded.zone_state, "
            + "zone_1_ticks = excluded.zone_1_ticks, zone_2_ticks = excluded.zone_2_ticks, zone_3_ticks = excluded.zone_3_ticks, "
            + "zone_4_ticks = excluded.zone_4_ticks, zone_5_ticks = excluded.zone_5_ticks, "
            + "out_of_range_ticks = excluded.out_of_range_ticks;";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$revision", sessionRevision);
        _ = command.Parameters.AddWithValue("$zones", zoneRevision);
        _ = command.Parameters.AddWithValue("$eligible", summary.Eligible.Ticks);
        _ = command.Parameters.AddWithValue("$covered", summary.Covered.Ticks);
        _ = command.Parameters.AddWithValue("$coverage", ToText(summary.CoveragePercent));
        _ = command.Parameters.AddWithValue("$average", summary.AverageBpm is { } average ? ToText(average) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$peak", summary.PeakBpm is { } peak ? peak : DBNull.Value);
        _ = command.Parameters.AddWithValue("$state", (int)summary.Zones.State);
        for (int index = 0; index < ZONES; index++)
        {
            _ = command.Parameters.AddWithValue("$z" + (index + 1).ToString(CultureInfo.InvariantCulture), summary.Zones.Durations[index].Ticks);
        }

        _ = command.Parameters.AddWithValue("$outside", summary.Zones.OutOfRange.Ticks);
        _ = command.ExecuteNonQuery();
    }

    private static string ToText(decimal value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static decimal ToDecimal(string text)
    {
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
            ? value
            : throw new InvalidDataException("The store has a heart rate summary with a number that is not valid.");
    }
}
