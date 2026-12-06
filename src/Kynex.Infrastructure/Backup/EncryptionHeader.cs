using System;
using System.Buffers.Binary;
using System.IO;
using Kynex.Core.Backup;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// The header of an encrypted backup file: the magic text, the version, the key derivation, its iteration count, the salt
/// and the chunk size. Each chunk authenticates the header, so a change to the header makes the file fail.
/// </summary>
/// <param name="Iterations">The PBKDF2 iteration count.</param>
/// <param name="Salt">The random salt.</param>
/// <param name="ChunkBytes">The plaintext size of each chunk apart from the last.</param>
internal sealed record EncryptionHeader(int Iterations, byte[] Salt, int ChunkBytes)
{
    /// <summary>The length of the header in bytes.</summary>
    public const int LENGTH = 8 + 1 + 1 + 4 + 1 + SALT_BYTES + 4;

    /// <summary>The length of the salt in bytes.</summary>
    public const int SALT_BYTES = 16;

    /// <summary>The fewest iterations that a reader accepts.</summary>
    public const int MINIMUM_ITERATIONS = 100_000;

    /// <summary>The most iterations that a reader accepts.</summary>
    public const int MAXIMUM_ITERATIONS = 10_000_000;

    /// <summary>The smallest chunk that a reader accepts.</summary>
    public const int MINIMUM_CHUNK = 4096;

    /// <summary>The largest chunk that a reader accepts.</summary>
    public const int MAXIMUM_CHUNK = 4 * 1024 * 1024;

    private const byte VERSION = 1;
    private const byte PBKDF2_SHA256 = 1;

    /// <summary>Gets the magic text at the start of an encrypted backup file.</summary>
    public static ReadOnlySpan<byte> Magic => "KYNEXENC"u8;

    /// <summary>Writes the header.</summary>
    /// <returns>The header bytes.</returns>
    public byte[] ToBytes()
    {
        byte[] bytes = new byte[LENGTH];
        Span<byte> span = bytes;
        Magic.CopyTo(span);
        span[8] = VERSION;
        span[9] = PBKDF2_SHA256;
        BinaryPrimitives.WriteInt32LittleEndian(span[10..], Iterations);
        span[14] = SALT_BYTES;
        Salt.CopyTo(span[15..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[(15 + SALT_BYTES)..], ChunkBytes);
        return bytes;
    }

    /// <summary>Reads and checks a header.</summary>
    /// <param name="bytes">The first <see cref="LENGTH"/> bytes of the file.</param>
    /// <returns>The header.</returns>
    /// <exception cref="BackupException">The header is not a Kynex header, or a newer Kynex wrote it, or a value is out of range.</exception>
    public static EncryptionHeader Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < LENGTH || !bytes[..8].SequenceEqual(Magic))
        {
            throw new BackupException(BackupFailure.NotABackup, "The file is not an encrypted Kynex backup file.");
        }

        if (bytes[8] > VERSION || bytes[9] != PBKDF2_SHA256)
        {
            throw new BackupException(BackupFailure.NewerVersion, "A newer Kynex encrypted the backup file.");
        }

        int iterations = BinaryPrimitives.ReadInt32LittleEndian(bytes[10..]);
        int chunk = BinaryPrimitives.ReadInt32LittleEndian(bytes[(15 + SALT_BYTES)..]);
        bool valid = bytes[8] == VERSION
            && bytes[14] == SALT_BYTES
            && iterations is >= MINIMUM_ITERATIONS and <= MAXIMUM_ITERATIONS
            && chunk is >= MINIMUM_CHUNK and <= MAXIMUM_CHUNK;
        return valid
            ? new EncryptionHeader(iterations, bytes.Slice(15, SALT_BYTES).ToArray(), chunk)
            : throw new BackupException(BackupFailure.Damaged, "The header of the encrypted backup file is not valid.");
    }

    /// <summary>Tells whether a file starts with the magic text of an encrypted backup file. The position does not change.</summary>
    /// <param name="file">The file. The stream must be able to seek.</param>
    /// <returns>True when the file is encrypted.</returns>
    public static bool IsEncrypted(Stream file)
    {
        long position = file.Position;
        Span<byte> start = stackalloc byte[8];
        int read = file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        file.Position = position;
        return read == start.Length && start.SequenceEqual(Magic);
    }
}
