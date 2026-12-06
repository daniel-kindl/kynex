using System;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.HeartRate;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the heart rate ledger and the preferred sensor in the transaction of a session unit.</summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class HeartRateRows(Func<SqliteCommand> createCommand)
{
    /// <summary>Adds an entry at the end of the ledger of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="entry">The entry.</param>
    public void Append(string sessionId, HeartRateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Sensor is { } sensor)
        {
            SaveSensor(sensor);
        }

        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO heart_rate_entry (session_id, sequence, kind, sensor_address, received_utc, received_elapsed_ticks, beats_per_minute, contact) "
            + "VALUES ($session, (SELECT coalesce(max(sequence), 0) + 1 FROM heart_rate_entry WHERE session_id = $session), "
            + "$kind, $sensor, $utc, $elapsed, $bpm, $contact);";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$kind", ToText(entry.Kind));
        _ = command.Parameters.AddWithValue("$sensor", (object?)entry.Sensor?.Address ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$utc", StoredValue.ToText(entry.Receipt.Utc));
        _ = command.Parameters.AddWithValue("$elapsed", entry.Receipt.Elapsed.Ticks);
        _ = command.Parameters.AddWithValue("$bpm", entry.BeatsPerMinute is { } beatsPerMinute ? beatsPerMinute : DBNull.Value);
        _ = command.Parameters.AddWithValue("$contact", entry.Contact is { } contact ? ToText(contact) : DBNull.Value);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the ledger of a session in the order of receipt.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="InvalidDataException">A row has an unknown kind or contact.</exception>
    public IReadOnlyList<HeartRateEntry> Read(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT e.kind, e.sensor_address, s.name, e.received_utc, e.received_elapsed_ticks, e.beats_per_minute, e.contact "
            + "FROM heart_rate_entry AS e LEFT JOIN heart_rate_sensor AS s ON s.address = e.sensor_address "
            + "WHERE e.session_id = $session ORDER BY e.sequence;";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<HeartRateEntry> entries = [];
        while (reader.Read())
        {
            entries.Add(ReadEntry(reader));
        }

        return entries;
    }

    /// <summary>Reads only the last entry of the ledger of a session, so a start does not read the whole ledger.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The last entry, or null when the session has none.</returns>
    /// <exception cref="InvalidDataException">The row has an unknown kind or contact.</exception>
    public HeartRateEntry? FindLast(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT e.kind, e.sensor_address, s.name, e.received_utc, e.received_elapsed_ticks, e.beats_per_minute, e.contact "
            + "FROM heart_rate_entry AS e LEFT JOIN heart_rate_sensor AS s ON s.address = e.sensor_address "
            + "WHERE e.session_id = $session ORDER BY e.sequence DESC LIMIT 1;";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? ReadEntry(reader) : null;
    }

    /// <summary>Reads the preferred sensor.</summary>
    /// <returns>The sensor, or null when the user has not selected one.</returns>
    public HeartRateSensor? FindPreferred()
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT s.address, s.name FROM preferred_sensor AS p JOIN heart_rate_sensor AS s ON s.address = p.address WHERE p.id = 1;";
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? new HeartRateSensor(reader.GetString(0), reader.GetString(1)) : null;
    }

    /// <summary>Saves the preferred sensor in place of the one before.</summary>
    /// <param name="sensor">The sensor.</param>
    public void SavePreferred(HeartRateSensor sensor)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        SaveSensor(sensor);
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO preferred_sensor (id, address) VALUES (1, $address) ON CONFLICT (id) DO UPDATE SET address = excluded.address;";
        _ = command.Parameters.AddWithValue("$address", sensor.Address);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Forgets the preferred sensor. The ledger keeps its entries and their sensors.</summary>
    public void ForgetPreferred()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM preferred_sensor WHERE id = 1;";
        _ = command.ExecuteNonQuery();
    }

    private void SaveSensor(HeartRateSensor sensor)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO heart_rate_sensor (address, name) VALUES ($address, $name) ON CONFLICT (address) DO UPDATE SET name = excluded.name;";
        _ = command.Parameters.AddWithValue("$address", sensor.Address);
        _ = command.Parameters.AddWithValue("$name", sensor.Name);
        _ = command.ExecuteNonQuery();
    }

    private static HeartRateEntry ReadEntry(SqliteDataReader reader)
    {
        HeartRateEntryKind kind = ToKind(reader.GetString(0));
        HeartRateSensor? sensor = reader.IsDBNull(1) ? null : new HeartRateSensor(reader.GetString(1), reader.GetString(2));
        HeartRateReceipt receipt = new(StoredValue.ToInstant(reader.GetString(3)), TimeSpan.FromTicks(reader.GetInt64(4)));
        return kind == HeartRateEntryKind.Sample
            ? HeartRateEntry.Sample(sensor ?? throw new InvalidDataException("A stored sample has no sensor."), reader.GetInt32(5), ToContact(reader.GetString(6)), receipt)
            : HeartRateEntry.Event(kind, sensor, receipt);
    }

    internal static string ToText(HeartRateEntryKind kind)
    {
        return kind switch
        {
            HeartRateEntryKind.Sample => "sample",
            HeartRateEntryKind.Connected => "connected",
            HeartRateEntryKind.Disconnected => "disconnected",
            HeartRateEntryKind.Reconnecting => "reconnecting",
            HeartRateEntryKind.Stale => "stale",
            HeartRateEntryKind.PermissionDenied => "permission-denied",
            HeartRateEntryKind.BluetoothOff => "bluetooth-off",
            HeartRateEntryKind.SourceChanged => "source-changed",
            HeartRateEntryKind.Stopped => "stopped",
            HeartRateEntryKind.Interrupted => "interrupted",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not defined."),
        };
    }

    internal static HeartRateEntryKind ToKind(string text)
    {
        return text switch
        {
            "sample" => HeartRateEntryKind.Sample,
            "connected" => HeartRateEntryKind.Connected,
            "disconnected" => HeartRateEntryKind.Disconnected,
            "reconnecting" => HeartRateEntryKind.Reconnecting,
            "stale" => HeartRateEntryKind.Stale,
            "permission-denied" => HeartRateEntryKind.PermissionDenied,
            "bluetooth-off" => HeartRateEntryKind.BluetoothOff,
            "source-changed" => HeartRateEntryKind.SourceChanged,
            "stopped" => HeartRateEntryKind.Stopped,
            "interrupted" => HeartRateEntryKind.Interrupted,
            _ => throw new InvalidDataException("The store has an unknown heart rate entry kind."),
        };
    }

    internal static string ToText(SensorContact contact)
    {
        return contact switch
        {
            SensorContact.NotSupported => "not-supported",
            SensorContact.NotDetected => "not-detected",
            SensorContact.Detected => "detected",
            _ => throw new ArgumentOutOfRangeException(nameof(contact), contact, "The contact is not defined."),
        };
    }

    internal static SensorContact ToContact(string text)
    {
        return text switch
        {
            "not-supported" => SensorContact.NotSupported,
            "not-detected" => SensorContact.NotDetected,
            "detected" => SensorContact.Detected,
            _ => throw new InvalidDataException("The store has an unknown sensor contact."),
        };
    }
}
