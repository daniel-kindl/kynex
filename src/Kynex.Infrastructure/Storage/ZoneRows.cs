using System;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.Progress;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the zone settings and the zone views of workouts in the transaction of a session unit.</summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class ZoneRows(Func<SqliteCommand> createCommand)
{
    private const string SOURCE_NONE = "none";
    private const string SOURCE_AGE = "age";
    private const string SOURCE_MAXIMUM = "maximum";
    private const int BOUNDARY_COUNT = 6;

    /// <summary>Reads the zone settings.</summary>
    /// <returns>The settings, or null when the user saved none.</returns>
    /// <exception cref="InvalidDataException">The row has values that are not valid.</exception>
    public ZoneSettings? FindSettings()
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT age, maximum_bpm, percent_0, percent_1, percent_2, percent_3, percent_4, percent_5 "
            + "FROM heart_rate_zone_setting WHERE id = 1;";
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        int[] percents = new int[BOUNDARY_COUNT];
        for (int index = 0; index < percents.Length; index++)
        {
            percents[index] = reader.GetInt32(2 + index);
        }

        return ZoneSettings.TryCreate(OptionalInt(reader, 0), OptionalInt(reader, 1), percents, out ZoneSettings? settings)
            ? settings
            : throw new InvalidDataException("The store has zone settings that are not valid.");
    }

    /// <summary>Saves the zone settings in place of the ones before.</summary>
    /// <param name="settings">The settings.</param>
    public void SaveSettings(ZoneSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO heart_rate_zone_setting (id, age, maximum_bpm, percent_0, percent_1, percent_2, percent_3, percent_4, percent_5) "
            + "VALUES (1, $age, $maximum, $p0, $p1, $p2, $p3, $p4, $p5) "
            + "ON CONFLICT (id) DO UPDATE SET age = excluded.age, maximum_bpm = excluded.maximum_bpm, "
            + "percent_0 = excluded.percent_0, percent_1 = excluded.percent_1, percent_2 = excluded.percent_2, "
            + "percent_3 = excluded.percent_3, percent_4 = excluded.percent_4, percent_5 = excluded.percent_5;";
        _ = command.Parameters.AddWithValue("$age", settings.Age is { } age ? age : DBNull.Value);
        _ = command.Parameters.AddWithValue("$maximum", settings.MaximumBpm is { } maximum ? maximum : DBNull.Value);
        for (int index = 0; index < BOUNDARY_COUNT; index++)
        {
            _ = command.Parameters.AddWithValue("$p" + index.ToString(System.Globalization.CultureInfo.InvariantCulture), settings.Percents[index]);
        }

        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the zone views of a workout by revision.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <returns>The views.</returns>
    /// <exception cref="InvalidDataException">A row has values that do not agree.</exception>
    public IReadOnlyList<SessionZoneView> ReadViews(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT revision, source, maximum_bpm, boundary_0, boundary_1, boundary_2, boundary_3, boundary_4, boundary_5, created_utc "
            + "FROM session_zone_view WHERE session_id = $session ORDER BY revision;";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<SessionZoneView> views = [];
        while (reader.Read())
        {
            MaximumSource source = ToSource(reader.GetString(1));
            List<int> boundaries = [];
            for (int index = 0; index < BOUNDARY_COUNT && !reader.IsDBNull(3 + index); index++)
            {
                boundaries.Add(reader.GetInt32(3 + index));
            }

            if (!ZoneSnapshot.TryRestore(source, OptionalInt(reader, 2), boundaries, out ZoneSnapshot? zones))
            {
                throw new InvalidDataException("The store has a zone view whose values do not agree.");
            }

            views.Add(new SessionZoneView(reader.GetInt32(0), zones, StoredValue.ToInstant(reader.GetString(9))));
        }

        return views;
    }

    /// <summary>Adds a zone view to a workout.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="view">The view.</param>
    public void AddView(string sessionId, SessionZoneView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO session_zone_view (session_id, revision, source, maximum_bpm, boundary_0, boundary_1, boundary_2, boundary_3, boundary_4, boundary_5, created_utc) "
            + "VALUES ($session, $revision, $source, $maximum, $b0, $b1, $b2, $b3, $b4, $b5, $created);";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$revision", view.Revision);
        _ = command.Parameters.AddWithValue("$source", ToText(view.Zones.Source));
        _ = command.Parameters.AddWithValue("$maximum", view.Zones.MaximumBpm is { } maximum ? maximum : DBNull.Value);
        for (int index = 0; index < BOUNDARY_COUNT; index++)
        {
            _ = command.Parameters.AddWithValue(
                "$b" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                index < view.Zones.Boundaries.Count ? view.Zones.Boundaries[index] : DBNull.Value);
        }

        _ = command.Parameters.AddWithValue("$created", StoredValue.ToText(view.CreatedAt));
        StoredValue.RequireOneRow(command);
    }

    private static int? OptionalInt(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) ? null : reader.GetInt32(column);
    }

    internal static string ToText(MaximumSource source)
    {
        return source switch
        {
            MaximumSource.None => SOURCE_NONE,
            MaximumSource.AgeEstimate => SOURCE_AGE,
            MaximumSource.Entered => SOURCE_MAXIMUM,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, message: null),
        };
    }

    internal static MaximumSource ToSource(string text)
    {
        return text switch
        {
            SOURCE_NONE => MaximumSource.None,
            SOURCE_AGE => MaximumSource.AgeEstimate,
            SOURCE_MAXIMUM => MaximumSource.Entered,
            _ => throw new InvalidDataException("The store has a zone source that this build does not know."),
        };
    }
}
