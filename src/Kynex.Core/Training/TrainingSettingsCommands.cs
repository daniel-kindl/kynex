using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>Reads and changes the training settings: the global rest default and the display units.</summary>
public sealed class TrainingSettingsCommands
{
    private const string READ_REST_DEFAULT = "read-rest-default";
    private const string SET_REST_DEFAULT = "set-rest-default";
    private const string READ_DISPLAY_UNITS = "read-display-units";
    private const string SET_DISPLAY_UNITS = "set-display-units";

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

    /// <summary>Reads the display units.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The units that the user set, or <see cref="DisplayUnits.Default"/>.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<DisplayUnits> GetDisplayUnitsAsync(CancellationToken cancellationToken)
    {
        return _repository.UpdateAsync(READ_DISPLAY_UNITS, static unit => unit.FindDisplayUnits() ?? DisplayUnits.Default, cancellationToken);
    }

    /// <summary>Changes the display units. Stored values do not change.</summary>
    /// <param name="units">The new units.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>A task that completes when the store committed the change.</returns>
    /// <exception cref="ArgumentNullException">The units are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A unit is not a defined value.</exception>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task SetDisplayUnitsAsync(DisplayUnits units, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(units);
        return !Enum.IsDefined(units.Weight) || !Enum.IsDefined(units.Distance)
            ? throw new ArgumentOutOfRangeException(nameof(units), units, "A display unit is not a defined value.")
            : _repository.UpdateAsync(
                SET_DISPLAY_UNITS,
                unit =>
                {
                    unit.SaveDisplayUnits(units);
                    return true;
                },
                cancellationToken);
    }
}
