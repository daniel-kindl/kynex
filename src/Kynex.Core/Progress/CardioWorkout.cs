using System;

namespace Kynex.Core.Progress;

/// <summary>The values of all cardio activities of one type in a completed workout. A value that the workout does not have is null.</summary>
/// <param name="SessionId">The workout.</param>
/// <param name="StartedAt">The start of the workout.</param>
/// <param name="UtcOffset">The UTC offset of the start, or null when the store kept none.</param>
/// <param name="Metres">The sum of the recorded distances in metres.</param>
/// <param name="Time">The active time. A pause does not count.</param>
/// <param name="SecondsPerKilometre">The active time for one kilometre, from the activities that have a time and a distance.</param>
/// <param name="AverageHeartRate">The average of the sensor in bpm by HR-001. A typed average does not count.</param>
public sealed record CardioWorkout(
    Guid SessionId,
    DateTimeOffset StartedAt,
    TimeSpan? UtcOffset,
    int? Metres,
    TimeSpan? Time,
    decimal? SecondsPerKilometre,
    decimal? AverageHeartRate);
