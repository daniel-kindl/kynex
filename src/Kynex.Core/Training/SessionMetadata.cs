using System;

namespace Kynex.Core.Training;

/// <summary>The stored values of a session that a correction changes apart from its activities and its times.</summary>
/// <param name="Revision">The local revision: 1 for a new session, and one more after each correction.</param>
/// <param name="Notes">The notes of the workout, or null when it has none.</param>
/// <param name="UtcOffset">The UTC offset of the local time at the start, or null when the store has none.</param>
public sealed record SessionMetadata(long Revision, string? Notes, TimeSpan? UtcOffset)
{
    /// <summary>Gets the values of a new session: revision 1, no notes and no offset.</summary>
    public static SessionMetadata Initial { get; } = new(1, Notes: null, UtcOffset: null);
}
