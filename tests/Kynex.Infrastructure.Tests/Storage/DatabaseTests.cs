using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class DatabaseTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SnapshotKeepsCommittedCatalog(bool writing)
    {
        using TemporaryDatabase source = new();
        using TemporaryDatabase copy = new();
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(source.Path, new CollectingLogger<SqliteWorkoutStore>());
        using SqliteConnection connection = source.OpenRaw();
        using SqliteTransaction? transaction = writing ? connection.BeginTransaction() : null;
        using SqliteCommand change = connection.CreateCommand();
        change.Transaction = transaction;
        change.CommandText = "DELETE FROM builtin_muscle;";
        if (writing)
        {
            _ = change.ExecuteNonQuery();
        }

        Assert.True(store.TrySnapshot(copy.Path));
        using SqliteConnection snapshot = copy.OpenRaw();
        using SqliteCommand query = snapshot.CreateCommand();
        query.CommandText = "SELECT builtin_key, exercise_id, name, measurement_form, muscle FROM builtin_exercise LEFT JOIN builtin_muscle USING (builtin_key) ORDER BY builtin_key, muscle;";
        using SqliteDataReader rows = query.ExecuteReader();
        foreach (ExerciseDefinition exercise in BuiltInExercises.All.OrderBy(static item => item.BuiltInKey, StringComparer.Ordinal))
        {
            foreach (string? muscle in BuiltInExercises.PrimaryMuscles(exercise.BuiltInKey!).Order(StringComparer.Ordinal).DefaultIfEmpty())
            {
                Assert.True(rows.Read());
                Assert.Equal(exercise.BuiltInKey, rows.GetString(0));
                Assert.Equal(exercise.Id, rows.GetGuid(1));
                Assert.Equal(exercise.Name, rows.GetString(2));
                Assert.Equal(StoredForm.ToText(exercise.Form), rows.GetString(3));
                Assert.Equal(muscle, rows.IsDBNull(4) ? null : rows.GetString(4));
            }
        }

        Assert.False(rows.Read());
    }

    [Fact]
    public void WrongVersionLeavesNoCopy()
    {
        using TemporaryDatabase source = new();
        using TemporaryDatabase copy = new();
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(source.Path, new CollectingLogger<SqliteWorkoutStore>());
        _ = source.Scalar("PRAGMA user_version = 1;");
        Assert.False(store.TrySnapshot(copy.Path));
        Assert.False(File.Exists(copy.Path));
    }

    [Fact]
    public async Task SnapshotWaitsForAnExclusiveOperation()
    {
        using TemporaryDatabase source = new();
        using TemporaryDatabase copy = new();
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(source.Path, new CollectingLogger<SqliteWorkoutStore>());
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<bool> exclusive = store.RunExclusiveAsync(
            () =>
            {
                entered.SetResult();
                release.Task.GetAwaiter().GetResult();
                return true;
            },
            CancellationToken.None);
        await entered.Task.ConfigureAwait(true);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<bool> snapshot = Task.Run(
            () =>
            {
                started.SetResult();
                return store.TrySnapshot(copy.Path);
            },
            TestContext.Current.CancellationToken);

        try
        {
            // The snapshot has started, so a snapshot that ignores the gate finishes well within this time.
            await started.Task.ConfigureAwait(true);
            _ = await Assert.ThrowsAsync<TimeoutException>(() => snapshot.WaitAsync(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken)).ConfigureAwait(true);
        }
        finally
        {
            _ = release.TrySetResult();
        }

        Assert.True(await exclusive.ConfigureAwait(true));
        Assert.True(await snapshot.ConfigureAwait(true));
    }
}
