using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// The names, the version and the manifest of a backup file (format version 1). The file is a ZIP file with three
/// entries: the manifest, the library and the workouts, one workout on each line.
/// </summary>
internal static class BackupFormat
{
    /// <summary>The name of the manifest entry.</summary>
    public const string MANIFEST = "manifest.json";

    /// <summary>The name of the library entry.</summary>
    public const string LIBRARY = "library.json";

    /// <summary>The name of the workouts entry.</summary>
    public const string WORKOUTS = "workouts.ndjson";

    /// <summary>The format name in the manifest.</summary>
    public const string FORMAT_NAME = "kynex-backup";

    /// <summary>The format version that this build writes and reads.</summary>
    public const int VERSION = 1;

    /// <summary>The deepest JSON nesting of an entry.</summary>
    public const int MAX_DEPTH = 32;

    private const string COUNTS = "counts";
    private const string ENTRIES = "entries";

    /// <summary>Gets the JSON options of the readers.</summary>
    public static JsonDocumentOptions ReadOptions { get; } = new() { MaxDepth = MAX_DEPTH };

    /// <summary>Gets the schema version of the store of this build.</summary>
    public static int CurrentSchemaVersion => StoreSchema.Migrations[^1].Version;

    /// <summary>Gives the SHA-256 of the JSON that a writer makes, in lower-case hexadecimal.</summary>
    /// <param name="write">Writes the JSON.</param>
    /// <returns>The SHA-256.</returns>
    public static string Hash(Action<Utf8JsonWriter> write)
    {
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            write(writer);
        }

        return Convert.ToHexStringLower(SHA256.HashData(buffer.WrittenSpan));
    }

    /// <summary>Writes the manifest.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="summary">The summary of the file.</param>
    /// <param name="entries">The size and the SHA-256 of the library and the workouts entry.</param>
    public static void WriteManifest(Utf8JsonWriter writer, BackupSummary summary, IReadOnlyList<ManifestEntry> entries)
    {
        writer.WriteStartObject();
        writer.WriteString("format", FORMAT_NAME);
        writer.WriteNumber("formatVersion", summary.FormatVersion);
        writer.WriteNumber("schemaVersion", summary.SchemaVersion);
        writer.WriteString("created", StoredValue.ToText(summary.CreatedAt));
        writer.WriteStartObject(COUNTS);
        writer.WriteNumber("workouts", summary.Counts.Workouts);
        writer.WriteNumber("heartRateEntries", summary.Counts.HeartRateEntries);
        writer.WriteNumber("tombstones", summary.Counts.Tombstones);
        writer.WriteNumber("routines", summary.Counts.Routines);
        writer.WriteNumber("customExercises", summary.Counts.CustomExercises);
        writer.WriteNumber("scheduleAssignments", summary.Counts.ScheduleAssignments);
        writer.WriteEndObject();
        writer.WriteStartArray(ENTRIES);
        foreach (ManifestEntry entry in entries)
        {
            writer.WriteStartObject();
            writer.WriteString("name", entry.Name);
            writer.WriteNumber("size", entry.Size);
            writer.WriteString("sha256", entry.Sha256);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>Reads the manifest and checks the format name and the versions.</summary>
    /// <param name="json">The manifest bytes.</param>
    /// <returns>The summary and the entries.</returns>
    /// <exception cref="BackupException">The manifest is not a Kynex manifest, or a newer Kynex made it.</exception>
    public static (BackupSummary Summary, Dictionary<string, ManifestEntry> Entries) ReadManifest(byte[] json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, ReadOptions);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("format", out JsonElement format)
                || !string.Equals(format.GetString(), FORMAT_NAME, StringComparison.Ordinal))
            {
                throw new BackupException(BackupFailure.NotABackup, "The manifest is not a Kynex backup manifest.");
            }

            int version = root.GetProperty("formatVersion").GetInt32();
            int schema = root.GetProperty("schemaVersion").GetInt32();
            if (version > VERSION || schema > CurrentSchemaVersion)
            {
                throw new BackupException(BackupFailure.NewerVersion, "A newer Kynex made the backup file.");
            }

            if (version < VERSION || schema < 1)
            {
                throw new BackupException(BackupFailure.InvalidContent, "The backup format version is not valid.");
            }

            JsonElement counts = root.GetProperty(COUNTS);
            BackupCounts backupCounts = new(
                counts.GetProperty("workouts").GetInt32(),
                counts.GetProperty("heartRateEntries").GetInt64(),
                counts.GetProperty("tombstones").GetInt32(),
                counts.GetProperty("routines").GetInt32(),
                counts.GetProperty("customExercises").GetInt32(),
                counts.GetProperty("scheduleAssignments").GetInt32());
            Dictionary<string, ManifestEntry> entries = [with(StringComparer.Ordinal)];
            foreach (JsonElement entry in root.GetProperty(ENTRIES).EnumerateArray())
            {
                ManifestEntry read = new(entry.GetProperty("name").GetString() ?? string.Empty, entry.GetProperty("size").GetInt64(), entry.GetProperty("sha256").GetString() ?? string.Empty);
                if (read.Size < 0 || !entries.TryAdd(read.Name, read))
                {
                    throw new BackupException(BackupFailure.InvalidContent, "The manifest has an entry that is not valid.");
                }
            }

            BackupSummary summary = new(StoredValue.ToInstant(root.GetProperty("created").GetString() ?? string.Empty), version, schema, backupCounts, IsEncrypted: false);
            return (summary, entries);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new BackupException(BackupFailure.InvalidContent, "The manifest cannot be read.", exception);
        }
    }

    /// <summary>Reads all bytes of a stream, up to a limit.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="maximumBytes">The limit.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="BackupException">The stream has more bytes than the limit.</exception>
    public static byte[] ReadAll(Stream stream, int maximumBytes)
    {
        using MemoryStream bytes = new();
        byte[] buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (bytes.Length + read > maximumBytes)
            {
                throw new BackupException(BackupFailure.TooLarge, "A backup entry is larger than the limit.");
            }

            bytes.Write(buffer, 0, read);
        }

        return bytes.ToArray();
    }
}
