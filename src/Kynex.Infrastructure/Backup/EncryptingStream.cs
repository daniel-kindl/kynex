using System;
using System.IO;
using System.Security.Cryptography;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Encrypts the bytes that it gets in chunks with AES-GCM. A full chunk goes out only when more bytes come, so
/// <see cref="Complete"/> can mark the true last chunk. A stream that is disposed before <see cref="Complete"/> writes no
/// last chunk, so a reader refuses the file.
/// </summary>
/// <param name="output">The output after the header. The stream does not dispose it.</param>
/// <param name="key">The key. The stream clears it on dispose.</param>
/// <param name="header">The header bytes.</param>
/// <param name="chunkBytes">The chunk size.</param>
internal sealed class EncryptingStream(Stream output, byte[] key, byte[] header, int chunkBytes) : Stream
{
    private const int TAG_BYTES = 16;

    private readonly AesGcm _aes = new(key, TAG_BYTES);
    private readonly byte[] _plain = new byte[chunkBytes];
    private readonly byte[] _cipher = new byte[chunkBytes];
    private int _buffered;
    private long _index;
    private bool _complete;

    /// <inheritdoc/>
    public override bool CanRead => false;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => true;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Writes the last chunk. Call it once, after the last write.</summary>
    public void Complete()
    {
        ObjectDisposedException.ThrowIf(_complete, this);
        WriteChunk(last: true);
        _complete = true;
        output.Flush();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_complete, this);
        while (!buffer.IsEmpty)
        {
            if (_buffered == _plain.Length)
            {
                WriteChunk(last: false);
            }

            int count = Math.Min(buffer.Length, _plain.Length - _buffered);
            buffer[..count].CopyTo(_plain.AsSpan(_buffered));
            _buffered += count;
            buffer = buffer[count..];
        }
    }

    /// <inheritdoc/>
    public override void WriteByte(byte value)
    {
        Write([value]);
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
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
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _aes.Dispose();
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(_plain);
        }

        base.Dispose(disposing);
    }

    private void WriteChunk(bool last)
    {
        Span<byte> tag = stackalloc byte[TAG_BYTES];
        _aes.Encrypt(BackupEncryption.Nonce(_index), _plain.AsSpan(0, _buffered), _cipher.AsSpan(0, _buffered), tag, BackupEncryption.Associated(header, last));
        output.Write(_cipher, 0, _buffered);
        output.Write(tag);
        _index++;
        _buffered = 0;
    }
}
