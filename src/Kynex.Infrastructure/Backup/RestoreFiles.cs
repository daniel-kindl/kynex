using System;
using System.IO;
using System.Text;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// The files of a backup and a restore in the work folder. The work folder is in the no-backup folder of the app, so
/// Android system backup does not copy a staged file, a snapshot or a staging copy.
/// </summary>
/// <param name="folder">The work folder.</param>
internal sealed class RestoreFiles(string folder)
{
    private const string PENDING = "restore-pending";

    /// <summary>Gets the path of the snapshot of the live file from before the restore.</summary>
    public string Snapshot => Path.Combine(folder, "rollback.db");

    /// <summary>Gets the path of the staging copy that gets the restore.</summary>
    public string Staging => Path.Combine(folder, "staging.db");

    /// <summary>Gives the path of the copy of a picked file.</summary>
    /// <param name="id">The staged backup.</param>
    /// <returns>The path.</returns>
    public string Picked(Guid id)
    {
        return Path.Combine(folder, id.ToString("N") + ".backup");
    }

    /// <summary>Gives the path of the decrypted ZIP file of an encrypted picked file.</summary>
    /// <param name="id">The staged backup.</param>
    /// <returns>The path.</returns>
    public string Decrypted(Guid id)
    {
        return Path.Combine(folder, id.ToString("N") + ".zip");
    }

    /// <summary>Gives the path of the temporary snapshot of a database export.</summary>
    /// <param name="id">The export.</param>
    /// <returns>The path.</returns>
    public string Export(Guid id)
    {
        return Path.Combine(folder, id.ToString("N") + ".export");
    }

    /// <summary>Creates the work folder when it does not exist.</summary>
    public void Prepare()
    {
        _ = Directory.CreateDirectory(folder);
    }

    /// <summary>Writes the pending marker durably: a new file, a flush to the disk, and a rename.</summary>
    /// <param name="restoreId">The restore.</param>
    public void WritePending(Guid restoreId)
    {
        string target = Path.Combine(folder, PENDING);
        string temporary = target + ".tmp";
        using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(Encoding.ASCII.GetBytes(restoreId.ToString("D")));
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, target, overwrite: true);
    }

    /// <summary>Reads the pending marker.</summary>
    /// <returns>The restore that did not end, or null.</returns>
    public Guid? ReadPending()
    {
        string path = Path.Combine(folder, PENDING);
        return File.Exists(path) && Guid.TryParseExact(File.ReadAllText(path, Encoding.ASCII), "D", out Guid id) ? id : null;
    }

    /// <summary>Deletes the snapshot, the staging copy and the pending marker.</summary>
    public void DeleteRestoreFiles()
    {
        DeleteDatabase(Staging);
        DeleteDatabase(Snapshot);
        File.Delete(Path.Combine(folder, PENDING));
        File.Delete(Path.Combine(folder, PENDING + ".tmp"));
    }

    /// <summary>Deletes each file in the work folder.</summary>
    public void DeleteAll()
    {
        if (Directory.Exists(folder))
        {
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                File.Delete(file);
            }
        }
    }

    /// <summary>Deletes the files of a staged backup.</summary>
    /// <param name="id">The staged backup.</param>
    public void DeleteStaged(Guid id)
    {
        File.Delete(Picked(id));
        File.Delete(Decrypted(id));
    }

    private static void DeleteDatabase(string path)
    {
        foreach (string suffix in (ReadOnlySpan<string>)["", "-wal", "-shm", "-journal"])
        {
            File.Delete(path + suffix);
        }
    }
}
