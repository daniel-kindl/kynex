using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// The app-private storage of the one update download (UPD-001 step 6): a record, a partial file and a verified file. It
/// is never in public storage. Each method throws an <see cref="UpdateDownloadStoreException"/> when the storage fails. A
/// stream that it opens throws an <see cref="IOException"/>.
/// </summary>
public interface IUpdateDownloadStore
{
    /// <summary>Reads the record.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The record, or null when there is none or it cannot be read.</returns>
    Task<DownloadRecord?> ReadRecordAsync(CancellationToken cancellationToken);

    /// <summary>Writes the record durably, so that a crash leaves the old or the new record.</summary>
    /// <param name="record">The record.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the write.</returns>
    Task SaveRecordAsync(DownloadRecord record, CancellationToken cancellationToken);

    /// <summary>Gets the length of the partial file.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The length, or 0 when there is no partial file.</returns>
    Task<long> GetPartialLengthAsync(CancellationToken cancellationToken);

    /// <summary>Cuts the partial file to a length. Length 0 leaves an empty file.</summary>
    /// <param name="length">The new length. It is not more than the current length.</param>
    /// <param name="cancellationToken">Cancels the change before it starts.</param>
    /// <returns>A task that completes after the change.</returns>
    Task SetPartialLengthAsync(long length, CancellationToken cancellationToken);

    /// <summary>Opens the partial file to add bytes at its end. <see cref="Stream.Flush()"/> writes the bytes to the disk.</summary>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The stream. The caller disposes it.</returns>
    Task<Stream> OpenPartialForAppendAsync(CancellationToken cancellationToken);

    /// <summary>Opens the partial file to read it.</summary>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The stream. The caller disposes it.</returns>
    Task<Stream> OpenPartialForReadAsync(CancellationToken cancellationToken);

    /// <summary>Makes the partial file the verified file.</summary>
    /// <param name="cancellationToken">Cancels the change before it starts.</param>
    /// <returns>A task that completes after the change.</returns>
    Task PromoteAsync(CancellationToken cancellationToken);

    /// <summary>Opens the verified file to read it.</summary>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The stream. The caller disposes it.</returns>
    Task<Stream> OpenVerifiedForReadAsync(CancellationToken cancellationToken);

    /// <summary>Gets the length of the verified file.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The length, or null when there is no verified file.</returns>
    Task<long?> GetVerifiedLengthAsync(CancellationToken cancellationToken);

    /// <summary>Tells whether the storage has a file of any kind, the record included.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>True when a file is there.</returns>
    Task<bool> HasFilesAsync(CancellationToken cancellationToken);

    /// <summary>Removes the record and each file.</summary>
    /// <param name="cancellationToken">Cancels the removal before it starts.</param>
    /// <returns>A task that completes after the removal.</returns>
    Task DeleteAllAsync(CancellationToken cancellationToken);

    /// <summary>Gets the free space of the storage for the app.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The free bytes.</returns>
    Task<long> GetFreeBytesAsync(CancellationToken cancellationToken);
}
