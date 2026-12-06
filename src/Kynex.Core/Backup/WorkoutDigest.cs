using System;

namespace Kynex.Core.Backup;

/// <summary>
/// The identity and the content of one completed workout that a restore compares. The content leaves out the revision
/// and the sensor names, so the same workout has the same checksum on each phone.
/// </summary>
/// <param name="Id">The stable identifier of the session.</param>
/// <param name="Revision">The revision.</param>
/// <param name="Content">The SHA-256 of the canonical content.</param>
/// <param name="StartedAt">The start of the first active period, for the preview.</param>
public sealed record WorkoutDigest(Guid Id, long Revision, string Content, DateTimeOffset StartedAt);
