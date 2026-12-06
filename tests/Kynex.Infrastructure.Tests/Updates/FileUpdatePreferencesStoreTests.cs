using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>R-045: the update preferences survive a restart, and a damaged file gives the defaults.</summary>
public sealed class FileUpdatePreferencesStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kynex-preferences-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_root, "update-preferences.json");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task BeforeTheFirstSaveTheDefaultsLoadAsync()
    {
        Assert.Equal(UpdatePreferences.Default, await new FileUpdatePreferencesStore(FilePath).LoadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ThePreferencesRoundTripAsync()
    {
        UpdatePreferences preferences = new()
        {
            DismissedVersion = "1.2.0",
            NotificationsEnabled = true,
            NotifiedVersion = "1.2.0",
            ConsentedDigest = new string('a', 64),
            ConsentedTag = "v1.2.0",
        };

        await new FileUpdatePreferencesStore(FilePath).SaveAsync(preferences, CancellationToken.None);

        Assert.Equal(preferences, await new FileUpdatePreferencesStore(FilePath).LoadAsync(CancellationToken.None));
        _ = Assert.Single(Directory.GetFiles(_root));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData(/*lang=json*/ """{"schema":9}""")]
    [InlineData(/*lang=json*/ """{"schema":1,"notificationsEnabled":"yes"}""")]
    public async Task ADamagedFileGivesTheDefaultsAsync(string text)
    {
        Directory.CreateDirectory(_root);
        await File.WriteAllTextAsync(FilePath, text, TestContext.Current.CancellationToken);

        Assert.Equal(UpdatePreferences.Default, await new FileUpdatePreferencesStore(FilePath).LoadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AWriteFailureThrowsTheStateExceptionAsync()
    {
        Directory.CreateDirectory(FilePath);

        _ = await Assert.ThrowsAsync<UpdateStateException>(() => new FileUpdatePreferencesStore(FilePath).SaveAsync(UpdatePreferences.Default, CancellationToken.None));
    }
}
