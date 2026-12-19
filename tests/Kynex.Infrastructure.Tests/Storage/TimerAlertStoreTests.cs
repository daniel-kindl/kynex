using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Training;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>R24 (`IT`): the setting Timer alerts is in the store, survives a restart, and an old or bad value reads as the default. The migration from schema 27 adds the column.</summary>
public sealed class TimerAlertStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public TimerAlertStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheAlertsAreSoundAndVibrationUntilTheUserSetsAnother()
    {
        Assert.Equal(TimerAlertMode.SoundAndVibration, await _store.Settings().GetTimerAlertAsync(Cancel));
    }

    [Theory]
    [InlineData(TimerAlertMode.SoundAndVibration)]
    [InlineData(TimerAlertMode.Vibration)]
    [InlineData(TimerAlertMode.Off)]
    public async Task TheSettingSurvivesARestart(TimerAlertMode mode)
    {
        await _store.Settings().SetTimerAlertAsync(mode, Cancel);

        Assert.Equal(mode, await new TrainingSettingsCommands(_store.Open()).GetTimerAlertAsync(Cancel));
    }

    [Fact]
    public async Task AnUndefinedModeIsRefused()
    {
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _store.Settings().SetTimerAlertAsync((TimerAlertMode)7, Cancel));
    }

    [Theory]
    [InlineData("loud")]
    [InlineData("")]
    public async Task AValueThatTheStoreDoesNotKnowReadsAsTheDefault(string stored)
    {
        _ = _store.Open();
        _database.Execute($"INSERT INTO training_setting (id, timer_alert) VALUES (1, '{stored}');");

        Assert.Equal(TimerAlertMode.SoundAndVibration, await _store.Settings().GetTimerAlertAsync(Cancel));
    }

    [Fact]
    public async Task TheSettingAndTheOtherTrainingSettingsDoNotChangeEachOther()
    {
        await _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(45), Cancel);
        await _store.Settings().SetLeadInAsync(TimeSpan.FromSeconds(5), Cancel);

        await _store.Settings().SetTimerAlertAsync(TimerAlertMode.Off, Cancel);
        await _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(60), Cancel);

        Assert.Equal(TimeSpan.FromSeconds(5), await _store.Settings().GetLeadInAsync(Cancel));
        Assert.Equal(TimerAlertMode.Off, await _store.Settings().GetTimerAlertAsync(Cancel));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM training_setting"));
    }

    [Fact]
    public void TheMigrationFromSchemaTwentySevenKeepsTheRowsAndAddsAnEmptyColumn()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(27)]);
        _database.Execute("INSERT INTO training_setting VALUES (1, 120, 5);");

        _ = SqliteWorkoutStore.Open(_database.Path, _logger);

        Assert.Equal(28, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(28, StoreSchema.Migrations[^1].Version);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM training_setting WHERE rest_seconds = 120 AND lead_in_seconds = 5 AND timer_alert IS NULL"));
    }

    [Fact]
    public void TheBackupCarriesTheSettingAndAnOlderFileHasNone()
    {
        BackupSettings settings = BackupSettings.Empty with { TimerAlert = TimerAlertMode.Off };
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            SettingsJson.WriteSettings(writer, settings);
        }

        using JsonDocument written = JsonDocument.Parse(buffer.ToArray());
        Assert.Equal(TimerAlertMode.Off, SettingsJson.ReadSettings(written.RootElement).TimerAlert);
        using JsonDocument old = JsonDocument.Parse("""{"units":null,"globalRest":null,"zones":null,"exerciseRests":[],"favorites":[]}""");
        Assert.Null(SettingsJson.ReadSettings(old.RootElement).TimerAlert);
        using JsonDocument bad = JsonDocument.Parse("""{"units":null,"globalRest":null,"zones":null,"exerciseRests":[],"favorites":[],"timerAlert":"loud"}""");
        _ = Assert.Throws<InvalidDataException>(() => SettingsJson.ReadSettings(bad.RootElement));
    }

    [Fact]
    public void TheSettingKeepsTheOldChecksumOfAnEmptyOrOlderSettingsBlock()
    {
        Assert.Null(BackupDigests.Settings(BackupSettings.Empty));
        Assert.NotNull(BackupDigests.Settings(BackupSettings.Empty with { TimerAlert = TimerAlertMode.Off }));
    }
}
