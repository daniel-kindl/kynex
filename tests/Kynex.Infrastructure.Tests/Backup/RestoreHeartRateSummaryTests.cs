using System;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Progress;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>AC-034: a restore removes each stored heart rate summary, because a summary is derived data (#101).</summary>
public sealed class RestoreHeartRateSummaryTests : IDisposable
{
    private static readonly Guid s_local = BackupHistory.Fixed(0x77777777, 1);
    private readonly RestoreHarness _phone = new();

    [Theory]
    [InlineData(RestoreMode.Merge)]
    [InlineData(RestoreMode.Replace)]
    public async Task ARestoreRemovesEachStoredSummary(RestoreMode mode)
    {
        HeartRateSummary summary = new(
            TimeSpan.FromMinutes(30),
            TimeSpan.FromMinutes(30),
            100m,
            140m,
            150,
            new ZoneTimes(ZoneState.NotConfigured, [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero], TimeSpan.Zero));
        _ = await _phone.Store().UpdateAsync("fill local", unit =>
        {
            unit.Save(FixtureWorkouts.Strength(s_local, revision: 1));
            unit.SaveHeartRateSummary(s_local, 1, -1, summary);
            return true;
        }, TestContext.Current.CancellationToken);
        Assert.Equal(1, _phone.Database.Scalar("SELECT count(*) FROM heart_rate_summary"));

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), mode);

        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM heart_rate_summary"));
    }

    public void Dispose()
    {
        _phone.Dispose();
    }
}
