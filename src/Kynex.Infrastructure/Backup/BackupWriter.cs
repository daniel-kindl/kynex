using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Backup;
using Kynex.Core.HeartRate;

namespace Kynex.Infrastructure.Backup;

/// <summary>Writes a backup file: the workouts one at a time, then the library, then the manifest with the checksums.</summary>
internal static class BackupWriter
{
    private static readonly byte[] LineEnd = [(byte)'\n'];

    /// <summary>Writes a backup file. The writer adds the sensors that the ledgers name to the library.</summary>
    /// <param name="output">The output. The output can be a stream that cannot seek.</param>
    /// <param name="library">The library. The writer ignores its sensors.</param>
    /// <param name="workouts">The completed workouts, read one at a time.</param>
    /// <param name="createdAt">When the backup starts.</param>
    /// <returns>The summary of the file.</returns>
    public static BackupSummary Write(Stream output, BackupLibrary library, IEnumerable<BackupWorkout> workouts, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(workouts);
        using ZipArchive archive = new(output, ZipArchiveMode.Create, leaveOpen: true);
        Dictionary<string, HeartRateSensor> sensors = [with(StringComparer.Ordinal)];
        int workoutCount = 0;
        long entryCount = 0;
        ManifestEntry workoutEntry = WriteEntry(archive, BackupFormat.WORKOUTS, stream =>
        {
            foreach (BackupWorkout workout in workouts)
            {
                using (Utf8JsonWriter writer = new(stream))
                {
                    WorkoutJson.WriteWorkout(writer, workout, withRevision: true);
                }

                stream.Write(LineEnd);
                workoutCount++;
                entryCount += workout.HeartRate.Count;
                foreach (HeartRateSensor sensor in workout.HeartRate.Select(static entry => entry.Sensor).OfType<HeartRateSensor>())
                {
                    sensors[sensor.Address] = sensor;
                }
            }
        });
        BackupLibrary named = library with { Sensors = [.. sensors.Values] };
        ManifestEntry libraryEntry = WriteEntry(archive, BackupFormat.LIBRARY, stream =>
        {
            using Utf8JsonWriter writer = new(stream);
            LibraryJson.WriteLibrary(writer, named);
        });
        BackupCounts counts = new(workoutCount, entryCount, library.Tombstones.Count, library.Routines.Count, library.CustomExercises.Count, library.Schedule.Assignments.Count);
        BackupSummary summary = new(createdAt, BackupFormat.VERSION, BackupFormat.CurrentSchemaVersion, counts, IsEncrypted: false);
        _ = WriteEntry(archive, BackupFormat.MANIFEST, stream =>
        {
            using Utf8JsonWriter writer = new(stream);
            BackupFormat.WriteManifest(writer, summary, [libraryEntry, workoutEntry]);
        });
        return summary;
    }

    private static ManifestEntry WriteEntry(ZipArchive archive, string name, Action<Stream> write)
    {
        ZipArchiveEntry entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using Stream stream = entry.Open();
        using HashingStream hashing = new(stream);
        write(hashing);
        return new ManifestEntry(name, hashing.BytesWritten, hashing.Sha256());
    }
}
