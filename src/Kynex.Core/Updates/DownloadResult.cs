namespace Kynex.Core.Updates;

/// <summary>The result of a download run.</summary>
/// <param name="Outcome">How the run ended.</param>
/// <param name="Failure">Why it failed, or none.</param>
/// <param name="Bytes">The bytes of the APK on disk at the end.</param>
public sealed record DownloadResult(DownloadOutcome Outcome, DownloadFailure Failure, long Bytes);
