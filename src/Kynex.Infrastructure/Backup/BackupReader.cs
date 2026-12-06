using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Backup;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Reads a backup file that is not encrypted. <see cref="Open"/> checks the entries, the manifest and the library.
/// <see cref="Validate"/> reads each workout once and checks the identifiers, the references and the counts. Each
/// failure is a <see cref="BackupException"/> with a category and no value of the file.
/// </summary>
internal sealed class BackupReader : IDisposable
{
    private readonly ZipArchive _archive;
    private readonly BackupLimits _limits;
    private readonly ManifestEntry _workouts;
    private readonly Dictionary<string, HeartRateSensor> _sensors;

    private BackupReader(ZipArchive archive, BackupLimits limits, BackupSummary summary, ManifestEntry workouts, BackupLibrary library)
    {
        _archive = archive;
        _limits = limits;
        Summary = summary;
        _workouts = workouts;
        Library = library;
        _sensors = [with(StringComparer.Ordinal)];
        if (!library.Sensors.All(sensor => _sensors.TryAdd(sensor.Address, sensor)))
        {
            throw new BackupException(BackupFailure.InvalidContent, "The backup file has a sensor two times.");
        }
    }

    /// <summary>Gets the summary from the manifest.</summary>
    public BackupSummary Summary { get; }

    /// <summary>Gets the library.</summary>
    public BackupLibrary Library { get; }

    /// <summary>Opens a backup file and checks its entries, its manifest and its library.</summary>
    /// <param name="file">The file. The stream must be able to seek. The reader does not dispose it.</param>
    /// <param name="limits">The limits.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="BackupException">The file is not a valid backup file.</exception>
    public static BackupReader Open(Stream file, BackupLimits limits)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(limits);
        if (file.Length > limits.FileBytes)
        {
            throw new BackupException(BackupFailure.TooLarge, "The backup file is larger than the limit.");
        }

        ZipArchive archive;
        try
        {
            archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException exception)
        {
            throw new BackupException(BackupFailure.NotABackup, "The file is not a ZIP file.", exception);
        }

        try
        {
            return OpenArchive(archive, limits);
        }
        catch
        {
            archive.Dispose();
            throw;
        }
    }

    /// <summary>Reads each workout. The last step checks the size and the checksum of the entry.</summary>
    /// <returns>The workouts in the order of the file.</returns>
    /// <exception cref="BackupException">A workout is not valid, or the entry does not match the manifest.</exception>
    public IEnumerable<BackupWorkout> ReadWorkouts()
    {
        using CheckedStream stream = new(OpenEntry(BackupFormat.WORKOUTS), _workouts.Size);
        foreach (byte[] line in LineReader.Read(stream, _limits.LineBytes))
        {
            yield return Parse(() =>
            {
                using JsonDocument document = JsonDocument.Parse(line, BackupFormat.ReadOptions);
                return WorkoutJson.ReadWorkout(document.RootElement, _sensors, _limits.EntriesPerWorkout);
            });
        }

        stream.Verify(_workouts.Sha256);
    }

    /// <summary>
    /// Reads each workout once and checks the file as a whole: unique identifiers, references, the counts of the manifest
    /// and the limits.
    /// </summary>
    /// <returns>The digest of the file for the restore planner.</returns>
    /// <exception cref="BackupException">The file is not valid.</exception>
    public HistoryDigest Validate()
    {
        BackupLibrary library = Library;
        HashSet<Guid> tombstones = Unique(library.Tombstones.Select(static tombstone => tombstone.SessionId));
        HashSet<Guid> exercises = Unique(library.CustomExercises.Select(static exercise => exercise.Id));
        HashSet<Guid> routines = Unique(library.Routines.Select(static routine => routine.Id));
        _ = Unique(library.Routines.SelectMany(static routine => routine.Activities).Select(static activity => activity.Id));
        bool known = library.Schedule.Assignments.All(assignment => routines.Contains(assignment.RoutineId))
            && library.Settings.Favorites.Concat(library.Settings.ExerciseRests.Keys).All(id => exercises.Contains(id) || BuiltInExercises.Find(id) is not null);
        if (!known)
        {
            throw new BackupException(BackupFailure.InvalidContent, "The backup file has a reference to a record that it does not have.");
        }

        HashSet<Guid> sessions = [];
        HashSet<Guid> children = [];
        List<WorkoutDigest> workouts = [];
        long entries = 0;
        foreach (BackupWorkout workout in ReadWorkouts())
        {
            WorkoutSession session = workout.Session;
            bool unique = !tombstones.Contains(session.Id)
                && sessions.Add(session.Id)
                && session.Activities.All(activity => children.Add(activity.Id) && activity.Sets.All(set => children.Add(set.Id)));
            if (!unique)
            {
                throw new BackupException(BackupFailure.InvalidContent, "The backup file has an identifier two times.");
            }

            if (workouts.Count >= _limits.Workouts)
            {
                throw new BackupException(BackupFailure.TooLarge, "The backup file has more workouts than the limit.");
            }

            entries += workout.HeartRate.Count;
            workouts.Add(BackupDigests.Workout(workout));
        }

        BackupCounts counts = new(workouts.Count, entries, library.Tombstones.Count, library.Routines.Count, library.CustomExercises.Count, library.Schedule.Assignments.Count);
        return counts == Summary.Counts
            ? new HistoryDigest(
                workouts,
                library.Tombstones,
                [.. library.Routines.Select(BackupDigests.Routine)],
                [.. library.CustomExercises.Select(BackupDigests.Exercise)],
                BackupDigests.Settings(library.Settings),
                BackupDigests.Schedule(library.Schedule))
            : throw new BackupException(BackupFailure.Damaged, "The record counts do not match the manifest.");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _archive.Dispose();
    }

    private static BackupReader OpenArchive(ZipArchive archive, BackupLimits limits)
    {
        string[] expected = [BackupFormat.MANIFEST, BackupFormat.LIBRARY, BackupFormat.WORKOUTS];
        List<string> names = [.. archive.Entries.Select(static entry => entry.FullName)];
        if (names.Count != expected.Length || !expected.All(names.Contains))
        {
            throw new BackupException(BackupFailure.NotABackup, "The file does not have the entries of a backup file.");
        }

        ZipArchiveEntry manifestEntry = archive.GetEntry(BackupFormat.MANIFEST)!;
        byte[] manifest;
        using (Stream stream = Decompress(manifestEntry))
        {
            manifest = BackupFormat.ReadAll(stream, limits.ManifestBytes);
        }

        (BackupSummary summary, Dictionary<string, ManifestEntry> entries) = BackupFormat.ReadManifest(manifest);
        if (entries.Count != 2
            || !entries.TryGetValue(BackupFormat.LIBRARY, out ManifestEntry? library)
            || !entries.TryGetValue(BackupFormat.WORKOUTS, out ManifestEntry? workouts))
        {
            throw new BackupException(BackupFailure.InvalidContent, "The manifest does not name the entries of a backup file.");
        }

        CheckSize(archive.GetEntry(BackupFormat.LIBRARY)!, library, limits);
        CheckSize(archive.GetEntry(BackupFormat.WORKOUTS)!, workouts, limits);
        if (library.Size > limits.LibraryBytes || library.Size + workouts.Size > limits.UncompressedBytes)
        {
            throw new BackupException(BackupFailure.TooLarge, "The backup file is larger than the limit when it is decompressed.");
        }

        if (summary.Counts.Workouts > limits.Workouts)
        {
            throw new BackupException(BackupFailure.TooLarge, "The backup file has more workouts than the limit.");
        }

        BackupLibrary read;
        using (CheckedStream stream = new(Decompress(archive.GetEntry(BackupFormat.LIBRARY)!), library.Size))
        {
            byte[] json = BackupFormat.ReadAll(stream, limits.LibraryBytes);
            stream.Verify(library.Sha256);
            read = Parse(() =>
            {
                using JsonDocument document = JsonDocument.Parse(json, BackupFormat.ReadOptions);
                return LibraryJson.ReadLibrary(document.RootElement);
            });
        }

        return new BackupReader(archive, limits, summary, workouts, read);
    }

    private static void CheckSize(ZipArchiveEntry entry, ManifestEntry manifest, BackupLimits limits)
    {
        long compressed = Math.Max(entry.CompressedLength, 1);
        if (manifest.Size / compressed > limits.CompressionRatio)
        {
            throw new BackupException(BackupFailure.TooLarge, "A backup entry passes the limit of the compression ratio.");
        }
    }

    private static Stream Decompress(ZipArchiveEntry entry)
    {
        try
        {
            return entry.Open();
        }
        catch (InvalidDataException exception)
        {
            throw new BackupException(BackupFailure.Damaged, "A backup entry cannot be decompressed.", exception);
        }
    }

    private static HashSet<Guid> Unique(IEnumerable<Guid> ids)
    {
        HashSet<Guid> set = [];
        return ids.All(set.Add) ? set : throw new BackupException(BackupFailure.InvalidContent, "The backup file has an identifier two times.");
    }

    private static T Parse<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or FormatException or KeyNotFoundException
            or InvalidOperationException or ArgumentException or OverflowException)
        {
            throw new BackupException(BackupFailure.InvalidContent, "A backup record is not valid.", exception);
        }
    }

    private Stream OpenEntry(string name)
    {
        return Decompress(_archive.GetEntry(name)!);
    }
}
