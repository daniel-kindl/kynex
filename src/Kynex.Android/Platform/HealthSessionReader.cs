using System;
using System.Collections.Generic;
using Android.Content;
using Android.Content.PM;
using Android.Health.Connect.DataTypes;
using Kynex.Core.HealthSync;

namespace Kynex.Android.Platform;

/// <summary>
/// Reads the exercise sessions of the framework Health Connect API as <see cref="ExternalExerciseSession"/> values. The
/// name of the origin app comes from the package manager. When the phone does not show the app to Kynex, the name is null.
/// </summary>
/// <param name="context">The context for the package manager.</param>
internal sealed class HealthSessionReader(Context context)
{
    private readonly Dictionary<string, string?> _labels = [with(StringComparer.Ordinal)];

    /// <summary>Reads one exercise session.</summary>
    /// <param name="record">The platform record.</param>
    /// <returns>The session, or null when the record has no origin or no ID.</returns>
    public ExternalExerciseSession? Read(ExerciseSessionRecord record)
    {
        Metadata metadata = record.Metadata;
        string? package = metadata.DataOrigin.PackageName;
        string? recordId = metadata.Id;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(recordId))
        {
            return null;
        }

        TimeSpan? offset = record.StartZoneOffset is { } zone ? TimeSpan.FromSeconds(zone.TotalSeconds) : null;
        return new ExternalExerciseSession(
            package,
            recordId,
            metadata.ClientRecordId,
            Label(package),
            new HealthInterval(HealthRecordFactory.ToTime(record.StartTime), HealthRecordFactory.ToTime(record.EndTime)),
            offset,
            HealthRecordFactory.FromPlatform(record.ExerciseType),
            HealthRecordFactory.ToTime(metadata.LastModifiedTime));
    }

    private string? Label(string package)
    {
        if (_labels.TryGetValue(package, out string? known))
        {
            return known;
        }

        string? label = null;
        try
        {
            PackageManager manager = context.PackageManager!;
            using PackageManager.ApplicationInfoFlags flags = PackageManager.ApplicationInfoFlags.Of(0)!;
            using ApplicationInfo info = manager.GetApplicationInfo(package, flags)!;
            label = manager.GetApplicationLabel(info);
        }
        catch (PackageManager.NameNotFoundException)
        {
            // The phone hides the app from Kynex, or the app is gone. History then says "From another app".
        }

        _labels[package] = label;
        return label;
    }
}
