using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredExerciseTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps)]
    [InlineData(MeasurementForm.Reps)]
    [InlineData(MeasurementForm.AssistedReps)]
    [InlineData(MeasurementForm.Duration)]
    [InlineData(MeasurementForm.WeightAndDuration)]
    [InlineData(MeasurementForm.Bodyweight)]
    public async Task ACustomExerciseSurvivesARestart(MeasurementForm form)
    {
        Guid id = Guid.NewGuid();

        CatalogCommandResult created = await Catalog().CreateCustomAsync(id, "Sled push", form, Cancel);

        Assert.Equal(CatalogCommandOutcome.Applied, created.Outcome);
        ExerciseDefinition? reopened = await Catalog().FindAsync(id, Cancel);
        Assert.Equal(new ExerciseDefinition(id, "Sled push", form, BuiltInKey: null, IsArchived: false), reopened);
        Assert.False(reopened!.IsBuiltIn);
    }

    [Fact]
    public async Task AnArchivedCustomExerciseStaysArchivedAfterARestart()
    {
        Guid id = Guid.NewGuid();
        _ = await Catalog().CreateCustomAsync(id, "Sled push", MeasurementForm.WeightAndDuration, Cancel);

        CatalogCommandResult archived = await Catalog().ArchiveAsync(id, Cancel);

        Assert.Equal(CatalogCommandOutcome.Applied, archived.Outcome);
        Assert.True((await Catalog().FindAsync(id, Cancel))!.IsArchived);
    }

    [Fact]
    public async Task ABuiltInExerciseIsReadOnly()
    {
        ExerciseDefinition squat = BuiltInExercises.All[0];

        CatalogCommandResult result = await Catalog().ArchiveAsync(squat.Id, Cancel);

        Assert.Equal(CatalogCommandOutcome.ReadOnly, result.Outcome);
        Assert.Equal(squat, await Catalog().FindAsync(squat.Id, Cancel));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM custom_exercise"));
    }

    [Fact]
    public async Task ArchivingAnUnknownExerciseFindsNothing()
    {
        CatalogCommandResult result = await Catalog().ArchiveAsync(Guid.NewGuid(), Cancel);

        Assert.Equal(CatalogCommandOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ACustomExerciseCannotReuseAnIdentifier()
    {
        Guid id = Guid.NewGuid();
        _ = await Catalog().CreateCustomAsync(id, "Sled push", MeasurementForm.WeightAndDuration, Cancel);

        CatalogCommandResult again = await Catalog().CreateCustomAsync(id, "Sled pull", MeasurementForm.Reps, Cancel);
        CatalogCommandResult builtIn = await Catalog().CreateCustomAsync(BuiltInExercises.All[0].Id, "Squat", MeasurementForm.WeightAndReps, Cancel);

        Assert.Equal(CatalogCommandOutcome.DuplicateIdentifier, again.Outcome);
        Assert.Equal(CatalogCommandOutcome.DuplicateIdentifier, builtIn.Outcome);
        Assert.Equal("Sled push", (await Catalog().FindAsync(id, Cancel))!.Name);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM custom_exercise"));
    }

    [Fact]
    public async Task AFailedCatalogWriteKeepsTheOldState()
    {
        Guid id = Guid.NewGuid();
        _ = await Catalog().CreateCustomAsync(id, "Sled push", MeasurementForm.WeightAndDuration, Cancel);
        _database.Execute("CREATE TRIGGER fail_archive AFTER UPDATE ON custom_exercise BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        CatalogCommandResult result = await Catalog().ArchiveAsync(id, Cancel);

        Assert.Equal(CatalogCommandOutcome.StoreFailed, result.Outcome);
        Assert.False((await Catalog().FindAsync(id, Cancel))!.IsArchived);
        _ = Assert.Single(_logger.Entries);
    }

    [Fact]
    public async Task AStoredExerciseWithoutANameIsAStoreFailure()
    {
        Guid id = Guid.NewGuid();
        _ = await Catalog().CreateCustomAsync(id, "Sled push", MeasurementForm.WeightAndDuration, Cancel);
        _database.Execute("UPDATE custom_exercise SET name = '';");

        CatalogCommandResult result = await Catalog().ArchiveAsync(id, Cancel);

        Assert.Equal(CatalogCommandOutcome.StoreFailed, result.Outcome);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private ExerciseCatalogCommands Catalog()
    {
        return new ExerciseCatalogCommands(SqliteWorkoutStore.Open(_database.Path, _logger));
    }
}
