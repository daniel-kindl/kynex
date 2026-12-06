using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

public sealed class SqliteUpdateStateStoreTests : IDisposable
{
    private static readonly DateTimeOffset Instant = new(2026, 12, 5, 12, 30, 15, 250, TimeSpan.Zero);
    private readonly TemporaryDatabase _database = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankPathIsRefused(string databasePath)
    {
        _ = Assert.Throws<ArgumentException>(() => SqliteUpdateStateStore.Open(databasePath));
    }

    [Fact]
    public async Task ANewFileGivesTheEmptyStateAsync()
    {
        SqliteUpdateStateStore store = SqliteUpdateStateStore.Open(_database.Path);

        UpdateState state = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(UpdateState.Empty, state);
        Assert.Equal(2, _database.Scalar("PRAGMA user_version"));
    }

    [Fact]
    public async Task KeepsEachFieldAcrossOpensAsync()
    {
        UpdateState saved = Full(manifestSequence: 7, ledgerSequence: 3);
        await SqliteUpdateStateStore.Open(_database.Path).SaveAsync(saved, CancellationToken.None);

        UpdateState loaded = await SqliteUpdateStateStore.Open(_database.Path).LoadAsync(CancellationToken.None);

        Assert.Equal(saved.TrustedManifest, loaded.TrustedManifest);
        Assert.Equal(saved.TrustedLedger.ToArray(), loaded.TrustedLedger.ToArray());
        Assert.Equal(saved.TrustedLedgerSequence, loaded.TrustedLedgerSequence);
        Assert.Equal(saved.LiveLedger.ToArray(), loaded.LiveLedger.ToArray());
        Assert.Equal(saved.LiveLedgerEntityTag, loaded.LiveLedgerEntityTag);
        Assert.Equal(saved.ReleaseList!.EntityTag, loaded.ReleaseList!.EntityTag);
        Assert.Equal(saved.ReleaseList.Body.ToArray(), loaded.ReleaseList.Body.ToArray());
        Assert.Equal(saved.Candidate!.Manifest.ToArray(), loaded.Candidate!.Manifest.ToArray());
        Assert.Equal(saved.Candidate.Signature.ToArray(), loaded.Candidate.Signature.ToArray());
        Assert.Equal(saved.Candidate.Notes, loaded.Candidate.Notes);
        Assert.Equal(saved.LastCompletedCheck, loaded.LastCompletedCheck);
        Assert.Equal(saved.NextAttemptAt, loaded.NextAttemptAt);
        Assert.Equal(saved.RateLimitedUntil, loaded.RateLimitedUntil);
        Assert.Equal(saved.FailureCount, loaded.FailureCount);
    }

    [Fact]
    public async Task ASecondSaveReplacesTheCachesAsync()
    {
        SqliteUpdateStateStore store = SqliteUpdateStateStore.Open(_database.Path);
        await store.SaveAsync(Full(manifestSequence: 7, ledgerSequence: 3), CancellationToken.None);

        await store.SaveAsync(Full(manifestSequence: 7, ledgerSequence: 3) with { Candidate = null, ReleaseList = null, LiveLedger = default, LiveLedgerEntityTag = null }, CancellationToken.None);
        UpdateState loaded = await store.LoadAsync(CancellationToken.None);

        Assert.Null(loaded.Candidate);
        Assert.Null(loaded.ReleaseList);
        Assert.True(loaded.LiveLedger.IsEmpty);
        Assert.Null(loaded.LiveLedgerEntityTag);
        Assert.Equal(7, loaded.TrustedManifest!.Sequence);
    }

    [Theory]
    [InlineData(6, 3)]
    [InlineData(7, 2)]
    [InlineData(null, 3)]
    [InlineData(7, null)]
    public async Task RefusesALowerTrustedSequenceAndKeepsTheStoredStateAsync(int? manifestSequence, int? ledgerSequence)
    {
        SqliteUpdateStateStore store = SqliteUpdateStateStore.Open(_database.Path);
        await store.SaveAsync(Full(manifestSequence: 7, ledgerSequence: 3), CancellationToken.None);

        _ = await Assert.ThrowsAsync<UpdateStateException>(() => store.SaveAsync(Full(manifestSequence, ledgerSequence), CancellationToken.None));
        UpdateState loaded = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(7, loaded.TrustedManifest!.Sequence);
        Assert.Equal(3, loaded.TrustedLedgerSequence);
    }

    [Fact]
    public async Task AcceptsAHigherTrustedSequenceAsync()
    {
        SqliteUpdateStateStore store = SqliteUpdateStateStore.Open(_database.Path);
        await store.SaveAsync(Full(manifestSequence: 7, ledgerSequence: 3), CancellationToken.None);

        await store.SaveAsync(Full(manifestSequence: 8, ledgerSequence: 4), CancellationToken.None);

        Assert.Equal(8, (await store.LoadAsync(CancellationToken.None)).TrustedManifest!.Sequence);
    }

    [Fact]
    public void AFileFromANewerBuildFailsWithAStoreError()
    {
        _database.Execute("PRAGMA user_version = 3;");

        UpdateStateException failure = Assert.Throws<UpdateStateException>(() => SqliteUpdateStateStore.Open(_database.Path));

        Assert.Equal(3, _database.Scalar("PRAGMA user_version"));
        Assert.Contains("schema version 3", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AVersionOneFileMovesToVersionTwoAndKeepsEachValueAsync()
    {
        UpdateState saved = Full(manifestSequence: 7, ledgerSequence: 3);
        await SqliteUpdateStateStore.Open(_database.Path).SaveAsync(saved, CancellationToken.None);
        _database.Execute("ALTER TABLE update_state DROP COLUMN candidate_notes; PRAGMA user_version = 1;");

        UpdateState loaded = await SqliteUpdateStateStore.Open(_database.Path).LoadAsync(CancellationToken.None);

        Assert.Equal(2, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(saved.TrustedManifest, loaded.TrustedManifest);
        Assert.Equal(saved.TrustedLedgerSequence, loaded.TrustedLedgerSequence);
        Assert.Equal(saved.Candidate!.Manifest.ToArray(), loaded.Candidate!.Manifest.ToArray());
        Assert.Equal(string.Empty, loaded.Candidate.Notes);
        Assert.Equal(saved.LastCompletedCheck, loaded.LastCompletedCheck);
    }

    [Fact]
    public void AFileThatIsNotADatabaseFailsWithAStoreError()
    {
        File.WriteAllText(_database.Path, "not a database, only synthetic test text that is long enough for SQLite to read a header");

        _ = Assert.Throws<UpdateStateException>(() => SqliteUpdateStateStore.Open(_database.Path));
    }

    [Fact]
    public async Task StoredDataThatDoesNotParseFailsWithAStoreErrorAsync()
    {
        SqliteUpdateStateStore store = SqliteUpdateStateStore.Open(_database.Path);
        await store.SaveAsync(Full(manifestSequence: 7, ledgerSequence: 3), CancellationToken.None);
        _database.Execute("DROP TRIGGER update_state_no_rollback; UPDATE update_state SET trusted_manifest_version = 'not a version';");

        _ = await Assert.ThrowsAsync<UpdateStateException>(() => store.LoadAsync(CancellationToken.None));
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    private static UpdateState Full(int? manifestSequence, int? ledgerSequence)
    {
        return new UpdateState
        {
            TrustedManifest = manifestSequence is { } sequence ? new TrustedManifest(sequence, ReleaseVersion.Parse("1.2.0")!, new string('a', 64)) : null,
            TrustedLedger = new byte[] { 1, 2, 3 },
            TrustedLedgerSequence = ledgerSequence,
            LiveLedger = new byte[] { 4, 5 },
            LiveLedgerEntityTag = "\"live\"",
            ReleaseList = new ReleaseListCache("W/\"list\"", new byte[] { 6, 7, 8 }),
            Candidate = new CachedCandidate(new byte[] { 0x80 }, new byte[] { 0x81, 0x82 }) { Notes = "Synthetic notes." },
            LastCompletedCheck = Instant,
            NextAttemptAt = Instant.AddMinutes(15),
            RateLimitedUntil = Instant.AddMinutes(1),
            FailureCount = 2,
        };
    }
}
