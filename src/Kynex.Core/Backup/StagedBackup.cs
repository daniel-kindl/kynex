using System;

namespace Kynex.Core.Backup;

/// <summary>A backup file that the store copied into its work folder. The store reads it and restores from it.</summary>
/// <param name="Id">The identifier of the copy in the work folder.</param>
/// <param name="IsEncrypted">True when a password protects the file.</param>
public sealed record StagedBackup(Guid Id, bool IsEncrypted);
