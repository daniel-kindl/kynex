using System;

namespace Kynex.Core.HealthSync;

/// <summary>The local revision of a completed workout, or of the tombstone of a deleted workout.</summary>
/// <param name="SessionId">The workout.</param>
/// <param name="Revision">The revision.</param>
public sealed record LocalRevision(Guid SessionId, long Revision);
