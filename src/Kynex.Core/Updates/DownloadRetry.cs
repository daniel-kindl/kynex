using System;

namespace Kynex.Core.Updates;

/// <summary>A retry of a download request after a transient failure (UPD-F01).</summary>
/// <param name="Tag">The release tag.</param>
/// <param name="Attempt">The number of the failed attempt, from 1.</param>
/// <param name="Category">Why the attempt failed.</param>
/// <param name="Delay">How long Kynex waits before the next attempt.</param>
public sealed record DownloadRetry(string Tag, int Attempt, RetryCategory Category, TimeSpan Delay);
