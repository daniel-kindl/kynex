namespace Kynex.Core.Backup;

/// <summary>A validated backup file: what its manifest says, and the digest of its records for the restore planner.</summary>
/// <param name="Summary">The summary.</param>
/// <param name="Digest">The digest.</param>
public sealed record BackupContents(BackupSummary Summary, HistoryDigest Digest);
