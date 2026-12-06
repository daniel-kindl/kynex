using System;
using Kynex.Core.Backup;

namespace Kynex.App;

/// <summary>The backup commands and the file picker that the backup screen uses.</summary>
/// <param name="commands">The backup commands.</param>
/// <param name="files">The file picker.</param>
public sealed class BackupServices(BackupCommands commands, IBackupFiles files)
{
    /// <summary>Gets the backup commands.</summary>
    public BackupCommands Commands { get; } = commands ?? throw new ArgumentNullException(nameof(commands));

    /// <summary>Gets the file picker.</summary>
    public IBackupFiles Files { get; } = files ?? throw new ArgumentNullException(nameof(files));
}
