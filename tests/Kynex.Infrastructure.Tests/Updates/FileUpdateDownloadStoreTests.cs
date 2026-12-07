using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>UPD-001 step 6: the app-private storage of the one update download.</summary>
public sealed class FileUpdateDownloadStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kynex-download-" + Guid.NewGuid().ToString("N"));
    private readonly FileUpdateDownloadStore _store;

    public FileUpdateDownloadStoreTests()
    {
        _store = new FileUpdateDownloadStore(Directory);
    }

    private string Directory => Path.Combine(_root, "updates");

    public void Dispose()
    {
        if (System.IO.Directory.Exists(_root))
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task AnEmptyStoreHasNoRecordAndNoFileAsync()
    {
        Assert.Null(await _store.ReadRecordAsync(CancellationToken.None));
        Assert.False(await _store.HasFilesAsync(CancellationToken.None));
        Assert.Equal(0, await _store.GetPartialLengthAsync(CancellationToken.None));
        Assert.Null(await _store.GetVerifiedLengthAsync(CancellationToken.None));
        Assert.True(await _store.GetFreeBytesAsync(CancellationToken.None) > 0);
    }

    [Fact]
    public async Task TheRecordRoundTripsAsync()
    {
        DownloadRecord record = Record() with { EntityTag = "\"apk-1\"", PartialBytes = 4096, IsVerified = true };

        await _store.SaveRecordAsync(record, CancellationToken.None);

        Assert.Equal(record, await new FileUpdateDownloadStore(Directory).ReadRecordAsync(CancellationToken.None));
        Assert.Empty(System.IO.Directory.GetFiles(Directory, "*.tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData(/*lang=json*/ """{"schema":2}""")]
    [InlineData(/*lang=json*/ """{"schema":1,"tag":"v1.2.0"}""")]
    public async Task AnUnreadableRecordIsNoRecordButAFileAsync(string text)
    {
        System.IO.Directory.CreateDirectory(Directory);
        await File.WriteAllTextAsync(Path.Combine(Directory, "download.json"), text, TestContext.Current.CancellationToken);

        Assert.Null(await _store.ReadRecordAsync(CancellationToken.None));
        Assert.True(await _store.HasFilesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AppendedBytesStayAfterAFlushAsync()
    {
        byte[] bytes = SyntheticApk.Bytes(10_000);
        Stream append = await _store.OpenPartialForAppendAsync(CancellationToken.None);
        await using (append.ConfigureAwait(false))
        {
            await append.WriteAsync(bytes.AsMemory(0, 6000), TestContext.Current.CancellationToken);
            await append.FlushAsync(TestContext.Current.CancellationToken);
        }

        append = await _store.OpenPartialForAppendAsync(CancellationToken.None);
        await using (append.ConfigureAwait(false))
        {
            await append.WriteAsync(bytes.AsMemory(6000), TestContext.Current.CancellationToken);
            await append.FlushAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(bytes.Length, await _store.GetPartialLengthAsync(CancellationToken.None));
        Assert.Equal(bytes, await ReadPartialAsync());
        Assert.True(await _store.HasFilesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SetPartialLengthCutsTheFileAsync()
    {
        await WritePartialAsync(SyntheticApk.Bytes(5000));

        await _store.SetPartialLengthAsync(1200, CancellationToken.None);

        Assert.Equal(1200, await _store.GetPartialLengthAsync(CancellationToken.None));
        await _store.SetPartialLengthAsync(0, CancellationToken.None);
        Assert.Equal(0, await _store.GetPartialLengthAsync(CancellationToken.None));
    }

    [Fact]
    public async Task PromoteMakesThePartialFileTheVerifiedFileAsync()
    {
        await WritePartialAsync(SyntheticApk.Bytes(5000));

        await _store.PromoteAsync(CancellationToken.None);

        Assert.Equal(5000, await _store.GetVerifiedLengthAsync(CancellationToken.None));
        Assert.Equal(0, await _store.GetPartialLengthAsync(CancellationToken.None));
        Assert.Equal(Path.Combine(Directory, "kynex-update.apk"), _store.VerifiedPath);
    }

    [Fact]
    public async Task TheVerifiedFileCanBeReadAgainForTheInstallCheckAsync()
    {
        byte[] apk = SyntheticApk.Bytes(5000);
        await WritePartialAsync(apk);
        await _store.PromoteAsync(CancellationToken.None);

        byte[] read;
        Stream file = await _store.OpenVerifiedForReadAsync(CancellationToken.None);
        await using (file)
        {
            MemoryStream copy = new();
            await using (copy.ConfigureAwait(false))
            {
                await file.CopyToAsync(copy, TestContext.Current.CancellationToken);
                read = copy.ToArray();
            }
        }

        Assert.Equal(apk, read);
    }

    [Fact]
    public async Task AMissingVerifiedFileThrowsTheStoreExceptionAsync()
    {
        _ = await Assert.ThrowsAsync<UpdateDownloadStoreException>(() => _store.OpenVerifiedForReadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task DeleteAllRemovesTheRecordAndEachFileAlsoAnUnknownFileAsync()
    {
        await _store.SaveRecordAsync(Record(), CancellationToken.None);
        await WritePartialAsync(SyntheticApk.Bytes(100));
        await File.WriteAllBytesAsync(Path.Combine(Directory, "left-over.tmp"), [1], TestContext.Current.CancellationToken);

        await _store.DeleteAllAsync(CancellationToken.None);

        Assert.False(await _store.HasFilesAsync(CancellationToken.None));
        Assert.Empty(System.IO.Directory.GetFileSystemEntries(Directory));
    }

    [Fact]
    public async Task AStorageFailureThrowsTheStoreExceptionAsync()
    {
        System.IO.Directory.CreateDirectory(_root);
        await File.WriteAllBytesAsync(Directory, [1], TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<UpdateDownloadStoreException>(() => _store.SaveRecordAsync(Record(), CancellationToken.None));
        _ = await Assert.ThrowsAsync<UpdateDownloadStoreException>(() => _store.OpenPartialForAppendAsync(CancellationToken.None));
    }

    [Fact]
    public void ADirectoryThatIsNotAbsoluteIsRefused()
    {
        _ = Assert.Throws<ArgumentException>(() => new FileUpdateDownloadStore("updates"));
    }

    [Fact]
    public async Task TheCleanupRemovesAPartialRecordWhosePartialFileIsGoneAsync()
    {
        await _store.SaveRecordAsync(Record() with { EntityTag = "\"apk-1\"", PartialBytes = 1000 }, CancellationToken.None);
        using UpdateDownloader downloader = new(new NoApkSource(), _store, new ManualTimeProvider(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero)), new UpdateDownloadLog(new CollectingLogger<UpdateDownloadLog>()));

        DownloadRecord? kept = await downloader.CleanUpAsync(status: null, new InstalledRelease(ReleaseVersion.Parse("1.0.0")!, 10, 36, ["arm64-v8a"]), CancellationToken.None);

        Assert.Null(kept);
        Assert.Null(await _store.ReadRecordAsync(CancellationToken.None));
        Assert.False(await _store.HasFilesAsync(CancellationToken.None));
    }

    private static DownloadRecord Record()
    {
        byte[] apk = SyntheticApk.Bytes(5000);
        return new DownloadRecord("v1.2.0", ReleaseVersion.Parse("1.2.0")!, 12, new string('d', 64), "kynex-1.2.0.apk", apk.Length, SyntheticApk.Sha256(apk), new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.FromHours(1)));
    }

    private async Task WritePartialAsync(byte[] bytes)
    {
        Stream append = await _store.OpenPartialForAppendAsync(CancellationToken.None).ConfigureAwait(false);
        await using (append.ConfigureAwait(false))
        {
            await append.WriteAsync(bytes, TestContext.Current.CancellationToken).ConfigureAwait(false);
            await append.FlushAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<byte[]> ReadPartialAsync()
    {
        Stream read = await _store.OpenPartialForReadAsync(CancellationToken.None).ConfigureAwait(false);
        await using (read.ConfigureAwait(false))
        {
            MemoryStream copy = new();
            await using (copy.ConfigureAwait(false))
            {
                await read.CopyToAsync(copy, TestContext.Current.CancellationToken).ConfigureAwait(false);
                return copy.ToArray();
            }
        }
    }

    /// <summary>An APK source that the cleanup must never call.</summary>
    private sealed class NoApkSource : IApkSource
    {
        public Task<ApkResponse> OpenAsync(ReleaseAsset apk, ApkRange? range, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("The cleanup sends no request.");
        }
    }
}
