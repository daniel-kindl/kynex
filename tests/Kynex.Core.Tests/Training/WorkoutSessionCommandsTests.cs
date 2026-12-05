using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class WorkoutSessionCommandsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ACustomExerciseWithoutANameIsRefusedBeforeTheStoreIsUsed(string name)
    {
        UnusedRepository repository = new();
        ExerciseCatalogCommands catalog = new(repository);

        void Create()
        {
            _ = catalog.CreateCustomAsync(Guid.NewGuid(), name, MeasurementForm.Reps, CancellationToken.None);
        }

        _ = Assert.IsType<ArgumentException>(Record.Exception(Create));
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public void ACustomExerciseWithAnUndefinedFormIsRefusedBeforeTheStoreIsUsed()
    {
        UnusedRepository repository = new();
        ExerciseCatalogCommands catalog = new(repository);

        void Create()
        {
            _ = catalog.CreateCustomAsync(Guid.NewGuid(), "Sled push", (MeasurementForm)99, CancellationToken.None);
        }

        _ = Assert.IsType<ArgumentOutOfRangeException>(Record.Exception(Create));
        Assert.Equal(0, repository.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ARoutineWithoutANameIsRefusedBeforeTheStoreIsUsed(string name)
    {
        UnusedRepository repository = new();
        RoutineCommands routines = new(repository);

        void Create()
        {
            _ = routines.CreateAsync(Guid.NewGuid(), name, CancellationToken.None);
        }

        void Rename()
        {
            _ = routines.RenameAsync(Guid.NewGuid(), name, CancellationToken.None);
        }

        void SaveAs()
        {
            _ = routines.SaveSessionAsRoutineAsync(Guid.NewGuid(), Guid.NewGuid(), name, CancellationToken.None);
        }

        _ = Assert.IsType<ArgumentException>(Record.Exception(Create));
        _ = Assert.IsType<ArgumentException>(Record.Exception(Rename));
        _ = Assert.IsType<ArgumentException>(Record.Exception(SaveAs));
        Assert.Equal(0, repository.Calls);
    }

    /// <summary>A repository that counts each call and does no work.</summary>
    private sealed class UnusedRepository : IWorkoutSessionRepository
    {
        public int Calls { get; private set; }

        public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromException<TResult>(new InvalidOperationException("The test does not expect a store call."));
        }

        public Task<TResult> ReadAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromException<TResult>(new InvalidOperationException("The test does not expect a store call."));
        }

        public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<WorkoutSession?>(null);
        }

        public Task<WorkoutSession?> FindOpenAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<WorkoutSession?>(null);
        }

        public Task<Routine?> FindRoutineAsync(Guid routineId, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<Routine?>(null);
        }
    }
}
