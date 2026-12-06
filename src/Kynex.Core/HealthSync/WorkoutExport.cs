using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.HealthSync;

/// <summary>The Health Connect records of one revision of a completed Kynex workout.</summary>
/// <param name="sessionId">The workout.</param>
/// <param name="revision">The local revision of the workout.</param>
/// <param name="session">The exercise session record.</param>
/// <param name="heartRate">The heart rate records, in order.</param>
public sealed class WorkoutExport(Guid sessionId, long revision, ExerciseSessionExport session, IReadOnlyList<HeartRateExport> heartRate)
{
    /// <summary>Gets the workout.</summary>
    public Guid SessionId { get; } = sessionId;

    /// <summary>Gets the local revision of the workout.</summary>
    public long Revision { get; } = revision;

    /// <summary>Gets the exercise session record.</summary>
    public ExerciseSessionExport Session { get; } = session ?? throw new ArgumentNullException(nameof(session));

    /// <summary>Gets the heart rate records, in order.</summary>
    public IReadOnlyList<HeartRateExport> HeartRate { get; } = heartRate ?? throw new ArgumentNullException(nameof(heartRate));

    /// <summary>Gets each record: the exercise session record first, then each heart rate record.</summary>
    public IReadOnlyList<OwnedHealthRecord> Records => [Session, .. HeartRate];

    /// <summary>Gets the key of each record, in the order of <see cref="Records"/>.</summary>
    public IReadOnlyList<OwnedRecordKey> Keys => [.. Records.Select(static record => record.Key)];
}
