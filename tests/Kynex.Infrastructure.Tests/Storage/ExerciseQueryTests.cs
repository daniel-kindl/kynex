using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class ExerciseQueryTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AnEmptyStoreHasNoFavoritesAndNoRecentExercises()
    {
        Assert.Empty(await Catalog().FavoritesAsync(Cancel));
        Assert.Empty(await Catalog().RecentAsync(10, Cancel));
    }

    [Fact]
    public async Task FavoritesSurviveARestartInNameOrder()
    {
        Guid sled = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndDuration);
        ExerciseDefinition plank = BuiltIn("plank");
        ExerciseDefinition deadlift = BuiltIn("deadlift");

        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().SetFavoriteAsync(sled, isFavorite: true, Cancel)).Outcome);
        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().SetFavoriteAsync(plank.Id, isFavorite: true, Cancel)).Outcome);
        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().SetFavoriteAsync(deadlift.Id, isFavorite: true, Cancel)).Outcome);

        Assert.Equal(["Deadlift", "Plank", "Sled push"], Names(await Catalog().FavoritesAsync(Cancel)), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AnUnmarkedFavoriteLeavesTheList()
    {
        ExerciseDefinition plank = BuiltIn("plank");
        _ = await Catalog().SetFavoriteAsync(plank.Id, isFavorite: true, Cancel);

        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().SetFavoriteAsync(plank.Id, isFavorite: false, Cancel)).Outcome);

        Assert.Empty(await Catalog().FavoritesAsync(Cancel));
    }

    [Fact]
    public async Task AnUnknownExerciseCannotBeAFavorite()
    {
        CatalogCommandResult result = await Catalog().SetFavoriteAsync(Guid.NewGuid(), isFavorite: true, Cancel);

        Assert.Equal(CatalogCommandOutcome.NotFound, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM favorite_exercise"));
    }

    [Fact]
    public async Task RecentExercisesAreNewestFirstWithoutDuplicatesUpToTheCount()
    {
        ExerciseDefinition squat = BuiltIn("back-squat");
        ExerciseDefinition bench = BuiltIn("bench-press");
        ExerciseDefinition row = BuiltIn("barbell-row");
        ExerciseDefinition plank = BuiltIn("plank");
        _ = await RecordSessionAsync(squat, bench);
        _ = await RecordSessionAsync(row, squat, plank);

        Assert.Equal(["Plank", "Back squat", "Barbell row", "Bench press"], Names(await Catalog().RecentAsync(10, Cancel)), StringComparer.Ordinal);
        Assert.Equal(["Plank", "Back squat"], Names(await Catalog().RecentAsync(2, Cancel)), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ADiscardedSessionDoesNotCountAsRecentUse()
    {
        ExerciseDefinition squat = BuiltIn("back-squat");
        ExerciseDefinition plank = BuiltIn("plank");
        _ = await RecordSessionAsync(squat);
        Guid discarded = await RecordSessionAsync([plank], complete: false);
        Assert.Equal(SessionCommandOutcome.Applied, (await Commands().DiscardAsync(discarded, Cancel)).Outcome);

        Assert.Equal(["Back squat"], Names(await Catalog().RecentAsync(10, Cancel)), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task TheRecentCountMustBePositive(int count)
    {
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Catalog().RecentAsync(count, Cancel));
    }

    [Fact]
    public async Task SearchFindsBuiltInAndCustomExercisesByAnyPartOfTheName()
    {
        _ = await Exercises.CreateAsync(_database, "Split squat", MeasurementForm.WeightAndReps);

        IReadOnlyList<ExerciseDefinition> found = await Catalog().SearchAsync("  SQUAT ", Cancel);

        Assert.Equal(["Back squat", "Bodyweight squat", "Bulgarian split squat", "Front squat", "Goblet squat", "Pistol squat", "Split squat"], Names(found), StringComparer.Ordinal);
    }

    [Fact]
    public async Task SearchWithNoMatchFindsNothing()
    {
        Assert.Empty(await Catalog().SearchAsync("zzz", Cancel));
    }

    [Fact]
    public async Task ABlankSearchListsEveryActiveExerciseInNameOrder()
    {
        _ = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndDuration);

        IReadOnlyList<ExerciseDefinition> found = await Catalog().SearchAsync("  ", Cancel);

        Assert.Equal(BuiltInExercises.All.Count + 1, found.Count);
        Assert.Equal(found.Select(static exercise => exercise.Name).Order(StringComparer.OrdinalIgnoreCase), Names(found), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AnArchivedExerciseIsInNoList()
    {
        Guid sled = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndDuration);
        _ = await Catalog().SetFavoriteAsync(sled, isFavorite: true, Cancel);
        ExerciseDefinition custom = (await Catalog().FindAsync(sled, Cancel))!;
        _ = await RecordSessionAsync(custom);

        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().ArchiveAsync(sled, Cancel)).Outcome);

        Assert.Empty(await Catalog().FavoritesAsync(Cancel));
        Assert.Empty(await Catalog().RecentAsync(10, Cancel));
        Assert.Empty(await Catalog().SearchAsync("sled", Cancel));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static ExerciseDefinition BuiltIn(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal));
    }

    private static string[] Names(IEnumerable<ExerciseDefinition> exercises)
    {
        return [.. exercises.Select(static exercise => exercise.Name)];
    }

    private Task<Guid> RecordSessionAsync(params ExerciseDefinition[] exercises)
    {
        return RecordSessionAsync(exercises, complete: true);
    }

    private async Task<Guid> RecordSessionAsync(ExerciseDefinition[] exercises, bool complete)
    {
        _clock.Advance(TimeSpan.FromHours(1));
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        foreach (ExerciseDefinition exercise in exercises)
        {
            Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, Guid.NewGuid(), exercise.Id, Cancel).ConfigureAwait(false)).Outcome);
        }

        if (complete)
        {
            Assert.Equal(SessionCommandOutcome.Applied, (await commands.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        }

        return sessionId;
    }

    private WorkoutSessionCommands Commands()
    {
        return new WorkoutSessionCommands(SqliteWorkoutStore.Open(_database.Path, _logger), _clock);
    }

    private ExerciseCatalogCommands Catalog()
    {
        return new ExerciseCatalogCommands(SqliteWorkoutStore.Open(_database.Path, _logger));
    }
}
