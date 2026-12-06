using System;
using System.Collections.Generic;
using System.Linq;
using Android.Health.Connect.DataTypes;
using Java.Time;
using Kynex.Core.HealthSync;
using Class = Java.Lang.Class;
using Record = Android.Health.Connect.DataTypes.Record;

namespace Kynex.Android.Platform;

/// <summary>
/// Converts between the Kynex records of HC-001 and the records of the framework Health Connect API. Each Kynex record
/// carries its client record ID and its version, so Health Connect keeps one record for each ID.
/// </summary>
internal static class HealthRecordFactory
{
    /// <summary>The Kynex type of each Health Connect type that Kynex writes. Each other type reads as other workout.</summary>
    private static readonly Dictionary<ExerciseSessionTypeEnum, HealthExerciseType> s_fromPlatform =
        Enum.GetValues<HealthExerciseType>().ToDictionary(ToPlatform);

    /// <summary>Gets the platform class of a record kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The class. The caller disposes it.</returns>
    public static Class RecordClass(HealthRecordKind kind)
    {
        return kind == HealthRecordKind.HeartRate ? Class.FromType(typeof(HeartRateRecord)) : Class.FromType(typeof(ExerciseSessionRecord));
    }

    /// <summary>Builds the platform record of a Kynex record.</summary>
    /// <param name="record">The Kynex record.</param>
    /// <returns>The platform record. The caller disposes it.</returns>
    /// <exception cref="ArgumentException">The record has a kind that the factory does not know.</exception>
    public static Record Build(OwnedHealthRecord record)
    {
        return record switch
        {
            ExerciseSessionExport session => BuildSession(session),
            HeartRateExport heartRate => BuildHeartRate(heartRate),
            _ => throw new ArgumentException("The record has an unknown kind.", nameof(record)),
        };
    }

    /// <summary>Converts a platform instant to a UTC time.</summary>
    /// <param name="instant">The instant.</param>
    /// <returns>The UTC time, with millisecond precision.</returns>
    public static DateTimeOffset ToTime(Instant instant)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(instant.ToEpochMilli());
    }

    /// <summary>Converts a UTC time to a platform instant.</summary>
    /// <param name="time">The time.</param>
    /// <returns>The instant. The caller disposes it.</returns>
    public static Instant ToInstant(DateTimeOffset time)
    {
        return Instant.OfEpochMilli(time.ToUnixTimeMilliseconds())!;
    }

    /// <summary>Converts a Health Connect exercise type to the Kynex type. A type that Kynex does not know is other workout.</summary>
    /// <param name="type">The Health Connect exercise type.</param>
    /// <returns>The Kynex type.</returns>
    public static HealthExerciseType FromPlatform(ExerciseSessionTypeEnum type)
    {
        return s_fromPlatform.GetValueOrDefault(type, HealthExerciseType.OtherWorkout);
    }

    private static ExerciseSessionTypeEnum ToPlatform(HealthExerciseType type)
    {
        return type switch
        {
            HealthExerciseType.StrengthTraining => ExerciseSessionTypeEnum.StrengthTraining,
            HealthExerciseType.StationaryBiking => ExerciseSessionTypeEnum.BikingStationary,
            HealthExerciseType.TreadmillRunning => ExerciseSessionTypeEnum.RunningTreadmill,
            HealthExerciseType.Walking => ExerciseSessionTypeEnum.Walking,
            HealthExerciseType.Biking => ExerciseSessionTypeEnum.Biking,
            HealthExerciseType.Running => ExerciseSessionTypeEnum.Running,
            HealthExerciseType.OtherWorkout => ExerciseSessionTypeEnum.OtherWorkout,
            _ => ExerciseSessionTypeEnum.OtherWorkout,
        };
    }

    private static Metadata BuildMetadata(OwnedHealthRecord record)
    {
        using Metadata.Builder builder = new();
        return builder
            .SetClientRecordId(record.Key.ClientRecordId)
            .SetClientRecordVersion(record.Version)
            .SetRecordingMethod(HealthRecordingMethod.ActivelyRecorded)
            .Build();
    }

    private static ExerciseSessionRecord BuildSession(ExerciseSessionExport session)
    {
        using Metadata metadata = BuildMetadata(session);
        using Instant start = ToInstant(session.Start);
        using Instant end = ToInstant(session.End);
        List<ExerciseSegment> pauses = [.. session.Pauses.Select(BuildPause)];
        try
        {
            using ExerciseSessionRecord.Builder builder = new(metadata, start, end, ToPlatform(session.ExerciseType));
            _ = builder.SetSegments(pauses);
            if (session.UtcOffset is { } offset)
            {
                using ZoneOffset zone = ZoneOffset.OfTotalSeconds((int)offset.TotalSeconds)!;
                _ = builder.SetStartZoneOffset(zone)!.SetEndZoneOffset(zone);
            }

            return builder.Build()!;
        }
        finally
        {
            foreach (ExerciseSegment pause in pauses)
            {
                pause.Dispose();
            }
        }
    }

    private static ExerciseSegment BuildPause(HealthInterval pause)
    {
        using Instant start = ToInstant(pause.Start);
        using Instant end = ToInstant(pause.End);
        using ExerciseSegment.Builder builder = new(start, end, ExerciseSegmentTypeEnum.Pause);
        return builder.Build();
    }

    private static HeartRateRecord BuildHeartRate(HeartRateExport heartRate)
    {
        using Metadata metadata = BuildMetadata(heartRate);
        using Instant start = ToInstant(heartRate.Start);
        using Instant end = ToInstant(heartRate.End);
        List<HeartRateRecord.HeartRateSample> samples = [];
        try
        {
            foreach (HeartRatePoint point in heartRate.Samples)
            {
                using Instant time = ToInstant(point.Time);
                samples.Add(new HeartRateRecord.HeartRateSample(point.BeatsPerMinute, time));
            }

            using HeartRateRecord.Builder builder = new(metadata, start, end, samples);
            return builder.Build();
        }
        finally
        {
            foreach (HeartRateRecord.HeartRateSample sample in samples)
            {
                sample.Dispose();
            }
        }
    }
}
