using System;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests;

/// <summary>Creates exercises in a test store.</summary>
internal static class Exercises
{
    public static async Task<Guid> CreateAsync(TemporaryDatabase database, string name, MeasurementForm form)
    {
        Guid id = Guid.NewGuid();
        ExerciseCatalogCommands catalog = new(SqliteWorkoutStore.Open(database.Path, new CollectingLogger<SqliteWorkoutStore>()));
        CatalogCommandResult result = await catalog.CreateCustomAsync(id, name, form, TestContext.Current.CancellationToken).ConfigureAwait(false);
        Assert.Equal(CatalogCommandOutcome.Applied, result.Outcome);
        return id;
    }
}
