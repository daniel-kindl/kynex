using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class BackupEncryptionTests
{
    private const string PASSWORD = "correct horse 7";
    private const int FEW_ITERATIONS = EncryptionHeader.MINIMUM_ITERATIONS;
    private const int SMALL_CHUNK = EncryptionHeader.MINIMUM_CHUNK;
    private const int CHUNK = SMALL_CHUNK + 16;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(SMALL_CHUNK)]
    [InlineData((SMALL_CHUNK * 3) + 17)]
    public void TheRightPasswordGivesTheSameBytes(int length)
    {
        byte[] plain = RandomNumberGenerator.GetBytes(length);

        Assert.Equal(plain, Decrypt(Encrypt(plain), PASSWORD));
    }

    [Fact]
    public void AWrongPasswordIsAWrongPassword()
    {
        AssertFailure(BackupFailure.WrongPassword, Encrypt(RandomNumberGenerator.GetBytes(SMALL_CHUNK * 2)), "correct horse 8");
    }

    [Fact]
    public void ThePasswordIsNormalized()
    {
        byte[] plain = RandomNumberGenerator.GetBytes(100);
        byte[] file = Encrypt(plain, "Café-Brücke".Normalize(NormalizationForm.FormC));

        Assert.Equal(plain, Decrypt(file, "Café-Brücke".Normalize(NormalizationForm.FormD)));
    }

    [Fact]
    public void AChangedByteInALaterChunkIsDamaged()
    {
        byte[] file = Encrypt(RandomNumberGenerator.GetBytes(SMALL_CHUNK * 3));
        file[EncryptionHeader.LENGTH + SMALL_CHUNK + 16 + 5] ^= 0x01;

        AssertFailure(BackupFailure.Damaged, file);
    }

    [Fact]
    public void AFileCutAtAChunkEndIsDamaged()
    {
        byte[] file = Encrypt(RandomNumberGenerator.GetBytes(SMALL_CHUNK * 3));

        AssertFailure(BackupFailure.Damaged, file[..(EncryptionHeader.LENGTH + ((SMALL_CHUNK + 16) * 2))]);
    }

    [Fact]
    public void ChunksInAnotherOrderAreDamaged()
    {
        byte[] file = Encrypt(RandomNumberGenerator.GetBytes((SMALL_CHUNK * 3) + 1));
        byte[] second = file.AsSpan(EncryptionHeader.LENGTH + CHUNK, CHUNK).ToArray();
        file.AsSpan(EncryptionHeader.LENGTH + (CHUNK * 2), CHUNK).CopyTo(file.AsSpan(EncryptionHeader.LENGTH + CHUNK));
        second.CopyTo(file.AsSpan(EncryptionHeader.LENGTH + (CHUNK * 2)));

        AssertFailure(BackupFailure.Damaged, file);
    }

    [Fact]
    public void AChangedHeaderFailsAtTheFirstChunk()
    {
        byte[] file = Encrypt(RandomNumberGenerator.GetBytes(100));
        file[20] ^= 0x01;

        AssertFailure(BackupFailure.WrongPassword, file);
    }

    [Fact]
    public void AHeaderWithTooFewIterationsIsRefused()
    {
        byte[] file = Encrypt(RandomNumberGenerator.GetBytes(100));
        Assert.True(BitConverter.TryWriteBytes(file.AsSpan(10, 4), 1000));

        AssertFailure(BackupFailure.Damaged, file);
    }

    [Fact]
    public void AHeaderOfANewerVersionIsRefused()
    {
        byte[] file = Encrypt(RandomNumberGenerator.GetBytes(100));
        file[8] = 2;

        AssertFailure(BackupFailure.NewerVersion, file);
    }

    [Fact]
    public void TwoFilesWithTheSamePasswordHaveAnotherSalt()
    {
        byte[] plain = RandomNumberGenerator.GetBytes(100);

        Assert.NotEqual(Encrypt(plain)[15..31], Encrypt(plain)[15..31]);
    }

    [Fact]
    public async Task AnEncryptedBackupHasNoReadableContentAndRestoresWithItsPassword()
    {
        byte[] plain = await BackupFiles.ExportFixtureAsync();
        byte[] file = Encrypt(plain);

        Assert.True(EncryptionHeader.IsEncrypted(new MemoryStream(file)));
        Assert.False(EncryptionHeader.IsEncrypted(new MemoryStream(plain)));
        string text = Encoding.Latin1.GetString(file);
        Assert.DoesNotContain("manifest.json", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Landmine", text, StringComparison.Ordinal);
        Assert.Equal(2, BackupFiles.Digest(Decrypt(file, PASSWORD)).Workouts.Count);
    }

    [Fact]
    public async Task AnEncryptedExportHasTheDefaultIterationsAndChunks()
    {
        using TemporaryDatabase database = new();
        SqliteWorkoutStore store = BackupFiles.Open(database);
        await BackupHistory.FillAsync(store);
        MemoryStream output = new();
        await using (output.ConfigureAwait(false))
        {
            BackupSummary summary = await new SqliteBackupStore(store).ExportAsync(output, BackupFiles.Now, PASSWORD, TestContext.Current.CancellationToken);

            EncryptionHeader header = EncryptionHeader.Parse(output.ToArray());
            Assert.True(summary.IsEncrypted);
            Assert.Equal(BackupEncryption.ITERATIONS, header.Iterations);
            Assert.Equal(BackupEncryption.CHUNK_BYTES, header.ChunkBytes);
            Assert.Equal(2, BackupFiles.Digest(Decrypt(output.ToArray(), PASSWORD)).Workouts.Count);
        }
    }

    private static byte[] Encrypt(byte[] plain, string password = PASSWORD)
    {
        using MemoryStream output = new();
        using (EncryptingStream encrypting = BackupEncryption.Encrypt(output, password, FEW_ITERATIONS, SMALL_CHUNK))
        {
            foreach (byte[] part in plain.Chunk(1000))
            {
                encrypting.Write(part);
            }

            encrypting.Complete();
        }

        return output.ToArray();
    }

    private static byte[] Decrypt(byte[] file, string password)
    {
        using MemoryStream output = new();
        BackupEncryption.Decrypt(new MemoryStream(file), output, password);
        return output.ToArray();
    }

    private static void AssertFailure(BackupFailure failure, byte[] file, string password = PASSWORD)
    {
        BackupException exception = Assert.Throws<BackupException>(() => Decrypt(file, password));
        Assert.Equal(failure, exception.Failure);
    }
}
