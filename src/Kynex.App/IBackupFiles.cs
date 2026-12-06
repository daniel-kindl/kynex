using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.App;

/// <summary>
/// The system file picker for backup files. The user picks the place and the name of each file, so Kynex needs no
/// storage permission and never sees a path.
/// </summary>
public interface IBackupFiles
{
    /// <summary>Asks the user where to save a new backup file.</summary>
    /// <param name="suggestedName">The file name that the picker suggests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A stream that writes the file, or null when the user cancels.</returns>
    Task<Stream?> CreateAsync(string suggestedName, CancellationToken cancellationToken);

    /// <summary>Asks the user for a backup file to restore.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A stream that reads the file, or null when the user cancels.</returns>
    Task<Stream?> OpenAsync(CancellationToken cancellationToken);
}
