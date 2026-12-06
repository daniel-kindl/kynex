using System;
using System.Collections.Generic;

namespace Kynex.Core.HealthSync;

/// <summary>The local state that the export compares, read in one transaction.</summary>
/// <param name="Workouts">The revision of each completed workout.</param>
/// <param name="Tombstones">The revision of each tombstone.</param>
/// <param name="Mappings">The ownership mapping of each workout that Kynex tried to write.</param>
/// <param name="Queue">The entries of the sync queue.</param>
/// <param name="ConnectedAt">When the sync first saw a granted permission, or null when it never did.</param>
public sealed record HealthExportSnapshot(
    IReadOnlyList<LocalRevision> Workouts,
    IReadOnlyList<LocalRevision> Tombstones,
    IReadOnlyList<HealthExportMapping> Mappings,
    IReadOnlyList<HealthQueueEntry> Queue,
    DateTimeOffset? ConnectedAt);
