using System;
using System.IO;
using System.Security.Cryptography;
using Kynex.Core.Backup;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Reads an entry of a backup file, counts the real bytes and computes their SHA-256. More bytes than the expected size
/// is a damaged file, so a false size in the ZIP directory cannot pass a limit.
/// </summary>
/// <param name="inner">The entry stream. The checked stream disposes it.</param>
/// <param name="expectedBytes">The size that the manifest gives.</param>
internal sealed class CheckedStream(Stream inner, long expectedBytes) : Stream
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    /// <summary>Gets the number of bytes read.</summary>
    public long BytesRead { get; private set; }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => BytesRead;
        set => throw new NotSupportedException();
    }

    /// <summary>Checks that the stream had the expected size and SHA-256.</summary>
    /// <param name="sha256">The expected SHA-256 in lower-case hexadecimal.</param>
    /// <exception cref="BackupException">The size or the SHA-256 does not match.</exception>
    public void Verify(string sha256)
    {
        string actual = Convert.ToHexStringLower(_hash.GetHashAndReset());
        if (BytesRead != expectedBytes || !string.Equals(actual, sha256, StringComparison.Ordinal))
        {
            throw new BackupException(BackupFailure.Damaged, "A backup entry does not match its size or checksum.");
        }
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        int read;
        try
        {
            read = inner.Read(buffer);
        }
        catch (InvalidDataException exception)
        {
            throw new BackupException(BackupFailure.Damaged, "A backup entry cannot be decompressed.", exception);
        }

        BytesRead += read;
        if (BytesRead > expectedBytes)
        {
            throw new BackupException(BackupFailure.Damaged, "A backup entry is larger than its manifest size.");
        }

        _hash.AppendData(buffer[..read]);
        return read;
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
            _hash.Dispose();
        }

        base.Dispose(disposing);
    }
}
