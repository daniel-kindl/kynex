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
    public void AnActivityWithoutAnExerciseNameIsRefusedBeforeTheStoreIsUsed(string exerciseName)
    {
        UnusedRepository repository = new();
        WorkoutSessionCommands commands = new(repository, TimeProvider.System);

        // The call must throw before it returns a task, so the store never runs.
        void AddActivity()
        {
            _ = commands.AddActivityAsync(Guid.NewGuid(), Guid.NewGuid(), exerciseName, MeasurementForm.WeightAndReps, CancellationToken.None);
        }

        Exception? failure = Record.Exception(AddActivity);

        _ = Assert.IsType<ArgumentException>(failure);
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
    }
}
