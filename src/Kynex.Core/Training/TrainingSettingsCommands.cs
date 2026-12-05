using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>Reads and changes the training settings: the global rest default.</summary>
public sealed class TrainingSettingsCommands
{
    private const string READ_REST_DEFAULT = "read-rest-default";
    private const string SET_REST_DEFAULT = "set-rest-default";

    private readonly IWorkoutSessionRepository _repository;

    /// <summary>Initializes a new instance of the <see cref="TrainingSettingsCommands"/> class.</summary>
    /// <param name="repository">The store.</param>
    public TrainingSettingsCommands(IWorkoutSessionRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
    }

    /// <summary>Gets the rest after a set when no routine activity or exercise override applies (P-003): 90 seconds.</summary>
    public static TimeSpan ShippedRestDefault { get; } = TimeSpan.FromSeconds(90);

    /// <summary>Reads the global rest default.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The global default that the user set, or <see cref="ShippedRestDefault"/>.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<TimeSpan> GetRestDefaultAsync(CancellationToken cancellationToken)
    {
        return _repository.UpdateAsync(READ_REST_DEFAULT, static unit => unit.FindGlobalRest() ?? ShippedRestDefault, cancellationToken);
    }

    /// <summary>Changes the global rest default. A rest that already runs keeps its duration.</summary>
    /// <param name="rest">The new default: whole seconds from zero to one day.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>A task that completes when the store committed the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rest is not whole seconds from zero to one day.</exception>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task SetRestDefaultAsync(TimeSpan rest, CancellationToken cancellationToken)
    {
        RestTimer.RequireValid(rest, nameof(rest));
        return _repository.UpdateAsync(
            SET_REST_DEFAULT,
            unit =>
            {
                unit.SaveGlobalRest(rest);
                return true;
            },
            cancellationToken);
    }
}
