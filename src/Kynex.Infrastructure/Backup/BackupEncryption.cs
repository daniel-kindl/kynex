using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Kynex.Core.Backup;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Encrypts a backup file with a password: PBKDF2-HMAC-SHA256 gives a 256-bit key from the password and a random salt,
/// and AES-GCM encrypts the file in chunks. The nonce of a chunk is its index, and each chunk authenticates the header and
/// a flag for the last chunk, so a change, a new order or a cut of the chunks makes the file fail. Each file has a new
/// salt, so each file has a new key.
/// </summary>
internal static class BackupEncryption
{
    /// <summary>The PBKDF2 iteration count of a new file.</summary>
    public const int ITERATIONS = 600_000;

    /// <summary>The chunk size of a new file.</summary>
    public const int CHUNK_BYTES = 1024 * 1024;

    private const int KEY_BYTES = 32;
    private const int NONCE_BYTES = 12;
    private const int TAG_BYTES = 16;

    /// <summary>Starts an encrypted file on an output.</summary>
    /// <param name="output">The output. The stream does not dispose it.</param>
    /// <param name="password">The password.</param>
    /// <param name="iterations">The PBKDF2 iteration count.</param>
    /// <param name="chunkBytes">The chunk size.</param>
    /// <returns>A stream that encrypts. Call <see cref="EncryptingStream.Complete"/> after the last write.</returns>
    public static EncryptingStream Encrypt(Stream output, string password, int iterations = ITERATIONS, int chunkBytes = CHUNK_BYTES)
    {
        EncryptionHeader header = new(iterations, RandomNumberGenerator.GetBytes(EncryptionHeader.SALT_BYTES), chunkBytes);
        byte[] headerBytes = header.ToBytes();
        output.Write(headerBytes);
        return new EncryptingStream(output, DeriveKey(password, header), headerBytes, chunkBytes);
    }

    /// <summary>Decrypts an encrypted file into an output.</summary>
    /// <param name="input">The encrypted file. The stream must be able to seek.</param>
    /// <param name="output">The output for the plaintext.</param>
    /// <param name="password">The password.</param>
    /// <exception cref="BackupException">The password is wrong, or the file is damaged or not valid.</exception>
    public static void Decrypt(Stream input, Stream output, string password)
    {
        byte[] headerBytes = new byte[EncryptionHeader.LENGTH];
        if (input.ReadAtLeast(headerBytes, headerBytes.Length, throwOnEndOfStream: false) != headerBytes.Length)
        {
            throw new BackupException(BackupFailure.NotABackup, "The file is too short to be an encrypted backup file.");
        }

        EncryptionHeader header = EncryptionHeader.Parse(headerBytes);
        byte[] key = DeriveKey(password, header);
        try
        {
            using AesGcm aes = new(key, TAG_BYTES);
            byte[] cipher = new byte[header.ChunkBytes + TAG_BYTES];
            byte[] plain = new byte[header.ChunkBytes];
            long index = 0;
            bool last = false;
            while (!last)
            {
                int read = input.ReadAtLeast(cipher, cipher.Length, throwOnEndOfStream: false);
                last = input.Position == input.Length;
                if (read < TAG_BYTES || (read < cipher.Length && !last))
                {
                    throw new BackupException(BackupFailure.Damaged, "The encrypted backup file ends in a chunk.");
                }

                int length = read - TAG_BYTES;
                try
                {
                    aes.Decrypt(Nonce(index), cipher.AsSpan(0, length), cipher.AsSpan(length, TAG_BYTES), plain.AsSpan(0, length), Associated(headerBytes, last));
                }
                catch (AuthenticationTagMismatchException exception)
                {
                    throw index == 0
                        ? new BackupException(BackupFailure.WrongPassword, "The password is wrong, or the start of the file is damaged.", exception)
                        : new BackupException(BackupFailure.Damaged, "A chunk of the encrypted backup file is damaged.", exception);
                }

                output.Write(plain, 0, length);
                index++;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <summary>Gives the nonce of a chunk: its index, big-endian, in the last eight bytes.</summary>
    /// <param name="index">The chunk index.</param>
    /// <returns>The nonce.</returns>
    internal static byte[] Nonce(long index)
    {
        byte[] nonce = new byte[NONCE_BYTES];
        BinaryPrimitives.WriteInt64BigEndian(nonce.AsSpan(4), index);
        return nonce;
    }

    /// <summary>Gives the associated data of a chunk: the header and the flag for the last chunk.</summary>
    /// <param name="header">The header bytes.</param>
    /// <param name="last">True for the last chunk.</param>
    /// <returns>The associated data.</returns>
    internal static byte[] Associated(byte[] header, bool last)
    {
        byte[] data = new byte[header.Length + 1];
        header.CopyTo(data, 0);
        data[^1] = last ? (byte)1 : (byte)0;
        return data;
    }

    private static byte[] DeriveKey(string password, EncryptionHeader header)
    {
        byte[] secret = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC));
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(secret, header.Salt, header.Iterations, HashAlgorithmName.SHA256, KEY_BYTES);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }
}
