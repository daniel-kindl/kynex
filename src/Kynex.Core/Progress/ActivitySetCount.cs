using System;

namespace Kynex.Core.Progress;

/// <summary>The number of working sets of one strength exercise in a completed workout.</summary>
/// <param name="StartedAt">The start of the workout.</param>
/// <param name="UtcOffset">The UTC offset of the start, or null when the store kept none.</param>
/// <param name="BuiltInKey">The key of the built-in exercise, or null for a custom exercise.</param>
/// <param name="Sets">The number of working sets.</param>
public sealed record ActivitySetCount(DateTimeOffset StartedAt, TimeSpan? UtcOffset, string? BuiltInKey, int Sets);
