using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Keeps the one update download in an app-private folder that only this store uses (UPD-001 step 6). On Android the
/// folder is in the no-backup files folder, so that no backup copies an APK. The record is a JSON file that a write
/// replaces through a temporary file. The store removes each file in the folder, also a file with an unknown name.
/// </summary>
public sealed class FileUpdateDownloadStore : IUpdateDownloadStore
{
    private const int SCHEMA = 1;
    private const string RECORD_FILE = "download.json";
    private const string PARTIAL_FILE = "kynex-update.partial";
    private const string VERIFIED_FILE = "kynex-update.apk";
    private const int MAX_RECORD_BYTES = 16 * 1024;

    private readonly string _folder;
    private readonly Func<string, long> _freeBytes;

    /// <summary>Initializes a store.</summary>
    /// <param name="folder">The absolute path of the app-private folder. The store makes it when it writes.</param>
    /// <param name="freeBytes">Gives the free bytes for the app at a path, or null to ask the file system.</param>
    public FileUpdateDownloadStore(string folder, Func<string, long>? freeBytes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        if (!Path.IsPathFullyQualified(folder))
        {
            throw new ArgumentException("The folder must be an absolute path.", nameof(folder));
        }

        _folder = folder;
        _freeBytes = freeBytes ?? FileSystemFreeBytes;
    }

    /// <summary>Gets the path of the verified APK. The installer reads it.</summary>
    public string VerifiedPath => Path.Combine(_folder, VERIFIED_FILE);

    private string RecordPath => Path.Combine(_folder, RECORD_FILE);

    private string PartialPath => Path.Combine(_folder, PARTIAL_FILE);

    /// <inheritdoc/>
    public async Task<DownloadRecord?> ReadRecordAsync(CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            FileInfo file = new(RecordPath);
            if (!file.Exists || file.Length > MAX_RECORD_BYTES)
            {
                return null;
            }

            bytes = await File.ReadAllBytesAsync(file.FullName, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new UpdateDownloadStoreException("The download record could not be read.", exception);
        }

        return DownloadRecordJson.Parse(bytes, SCHEMA);
    }

    /// <inheritdoc/>
    public Task SaveRecordAsync(DownloadRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();
        return Run("save the record", () =>
        {
            _ = Directory.CreateDirectory(_folder);
            string temporary = RecordPath + ".tmp";
            using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                DownloadRecordJson.Write(stream, record, SCHEMA);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, RecordPath, overwrite: true);
        });
    }

    /// <inheritdoc/>
    public Task<long> GetPartialLengthAsync(CancellationToken cancellationToken)
    {
        return Run("read the partial length", () => new FileInfo(PartialPath) is { Exists: true } file ? file.Length : 0);
    }

    /// <inheritdoc/>
    public Task SetPartialLengthAsync(long length, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        cancellationToken.ThrowIfCancellationRequested();
        return Run("cut the partial file", () =>
        {
            _ = Directory.CreateDirectory(_folder);
            using FileStream stream = new(PartialPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            stream.SetLength(Math.Min(length, stream.Length));
            stream.Flush(flushToDisk: true);
        });
    }

    /// <inheritdoc/>
    public Task<Stream> OpenPartialForAppendAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Run<Stream>("open the partial file", () =>
        {
            _ = Directory.CreateDirectory(_folder);
            return new DurableFileStream(PartialPath);
        });
    }

    /// <inheritdoc/>
    public Task<Stream> OpenPartialForReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Run<Stream>("read the partial file", () => new FileStream(PartialPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true));
    }

    /// <inheritdoc/>
    public Task PromoteAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Run("promote the partial file", () => File.Move(PartialPath, VerifiedPath, overwrite: true));
    }

    /// <inheritdoc/>
    public Task<Stream> OpenVerifiedForReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Run<Stream>("read the verified file", () => new FileStream(VerifiedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true));
    }

    /// <inheritdoc/>
    public Task<long?> GetVerifiedLengthAsync(CancellationToken cancellationToken)
    {
        return Run<long?>("read the verified length", () => new FileInfo(VerifiedPath) is { Exists: true } file ? file.Length : null);
    }

    /// <inheritdoc/>
    public Task<bool> HasFilesAsync(CancellationToken cancellationToken)
    {
        return Run("list the files", () => Directory.Exists(_folder) && Directory.EnumerateFileSystemEntries(_folder).GetEnumerator().MoveNext());
    }

    /// <inheritdoc/>
    public Task DeleteAllAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Run("remove the files", () =>
        {
            if (!Directory.Exists(_folder))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(_folder))
            {
                File.Delete(file);
            }

            foreach (string folder in Directory.GetDirectories(_folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    /// <inheritdoc/>
    public Task<long> GetFreeBytesAsync(CancellationToken cancellationToken)
    {
        return Run("read the free space", () =>
        {
            _ = Directory.CreateDirectory(_folder);
            return _freeBytes(_folder);
        });
    }

    private static long FileSystemFreeBytes(string path)
    {
        return new DriveInfo(path).AvailableFreeSpace;
    }

    private static Task<bool> Run(string operation, Action action)
    {
        return Run(operation, () =>
        {
            action();
            return true;
        });
    }

    private static Task<T> Run<T>(string operation, Func<T> action)
    {
        try
        {
            return Task.FromResult(action());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Task.FromException<T>(new UpdateDownloadStoreException("The download store could not " + operation + ".", exception));
        }
    }

    /// <summary>A file stream that adds at the end, and that writes to the disk on each flush.</summary>
    /// <param name="path">The path of the file.</param>
    private sealed class DurableFileStream(string path) : FileStream(path, FileMode.Append, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true)
    {
        public override void Flush()
        {
            Flush(flushToDisk: true);
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await base.FlushAsync(cancellationToken).ConfigureAwait(false);
            Flush(flushToDisk: true);
        }
    }

    /// <summary>The JSON form of the download record.</summary>
    private static class DownloadRecordJson
    {
        public static void Write(Stream stream, DownloadRecord record, int schema)
        {
            using Utf8JsonWriter writer = new(stream);
            writer.WriteStartObject();
            writer.WriteNumber("schema", schema);
            writer.WriteString("tag", record.Tag);
            writer.WriteString("version", record.Version.ToString());
            writer.WriteNumber("versionCode", record.VersionCode);
            writer.WriteString("manifestDigest", record.ManifestDigest);
            writer.WriteString("apkName", record.ApkName);
            writer.WriteNumber("apkSize", record.ApkSize);
            writer.WriteString("apkSha256", record.ApkSha256);
            writer.WriteString("startedAt", record.StartedAt);
            if (record.EntityTag is not null)
            {
                writer.WriteString("entityTag", record.EntityTag);
            }

            writer.WriteNumber("partialBytes", record.PartialBytes);
            writer.WriteBoolean("isVerified", record.IsVerified);
            writer.WriteEndObject();
        }

        private static string Text(JsonElement root, string name)
        {
            return root.GetProperty(name).GetString() is { Length: > 0 } text ? text : throw new FormatException(name + " is empty.");
        }

        public static DownloadRecord? Parse(byte[] bytes, int schema)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(bytes);
                JsonElement root = document.RootElement;
                return root.ValueKind != JsonValueKind.Object || root.GetProperty("schema").GetInt32() != schema
                    || ReleaseVersion.Parse(root.GetProperty("version").GetString()) is not { } version
                    ? null
                    : new DownloadRecord(
                    Text(root, "tag"),
                    version,
                    root.GetProperty("versionCode").GetInt32(),
                    Text(root, "manifestDigest"),
                    Text(root, "apkName"),
                    root.GetProperty("apkSize").GetInt64(),
                    Text(root, "apkSha256"),
                    root.GetProperty("startedAt").GetDateTimeOffset())
                    {
                        EntityTag = root.TryGetProperty("entityTag", out JsonElement entityTag) ? entityTag.GetString() : null,
                        PartialBytes = root.GetProperty("partialBytes").GetInt64(),
                        IsVerified = root.GetProperty("isVerified").GetBoolean(),
                    };
            }
            catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
            {
                return null;
            }
        }
    }
}
