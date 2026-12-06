using System;

namespace Kynex.Core.Backup;

/// <summary>What the manifest of a validated backup file says.</summary>
/// <param name="CreatedAt">When Kynex wrote the file.</param>
/// <param name="FormatVersion">The version of the file format.</param>
/// <param name="SchemaVersion">The store schema version of the app that wrote the file.</param>
/// <param name="Counts">The number of records of each kind.</param>
/// <param name="IsEncrypted">True when a password protects the file.</param>
public sealed record BackupSummary(DateTimeOffset CreatedAt, int FormatVersion, int SchemaVersion, BackupCounts Counts, bool IsEncrypted);
