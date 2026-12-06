using Kynex.Infrastructure.Backup;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>
/// The free storage that a restore needs: the snapshot and the staging copy of the store, the data of the file in the
/// staging copy, and the growth of the live store. On a new phone the store is almost empty, so the data of the file sets
/// the estimate.
/// </summary>
public sealed class RestoreSpaceTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(100, 0, 300)]
    [InlineData(0, 1_000, 2_000)]
    [InlineData(100, 1_000, 2_300)]
    public void TheEstimateCountsTheStoreThreeTimesAndTheDataOfTheFileTwice(long store, long incoming, long expected)
    {
        Assert.Equal(expected, SqliteBackupStore.SpaceNeeded(store, incoming));
    }
}
