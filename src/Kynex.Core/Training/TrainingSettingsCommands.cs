using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Progress;

namespace Kynex.Core.Training;

/// <summary>Reads and changes the training settings: the global rest default, the display units and the heart rate zones.</summary>
public sealed class TrainingSettingsCommands
{
    private const string READ_REST_DEFAULT = "read-rest-default";
    private const string SET_REST_DEFAULT = "set-rest-default";
    private const string READ_LEAD_IN = "read-lead-in";
    private const string SET_LEAD_IN = "set-lead-in";
    private const string READ_TIMER_ALERT = "read-timer-alert";
    private const string SET_TIMER_ALERT = "set-timer-alert";
    private const string READ_DISPLAY_UNITS = "read-display-units";
    private const string SET_DISPLAY_UNITS = "set-display-units";
    private const string READ_ZONE_SETTINGS = "read-zone-settings";
    private const string SET_ZONE_SETTINGS = "set-zone-settings";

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

    /// <summary>Gets the lead-in before a timed set when the user set none (R24): 3 seconds.</summary>
    public static TimeSpan ShippedLeadIn { get; } = TimeSpan.FromSeconds(3);

    /// <summary>Gets the lead-ins that the user can select (R24): 0, 3, 5 and 10 seconds.</summary>
    public static IReadOnlyList<TimeSpan> LeadInChoices { get; } = [TimeSpan.Zero, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)];

    /// <summary>Reads the lead-in before a timed set.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The lead-in that the user set, or <see cref="ShippedLeadIn"/>.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<TimeSpan> GetLeadInAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(READ_LEAD_IN, static unit => unit.FindLeadIn() ?? ShippedLeadIn, cancellationToken);
    }

    /// <summary>Changes the lead-in before a timed set. A timed set that runs keeps its lead-in.</summary>
    /// <param name="leadIn">One of <see cref="LeadInChoices"/>.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>A task that completes when the store committed the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The lead-in is not one of the choices.</exception>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task SetLeadInAsync(TimeSpan leadIn, CancellationToken cancellationToken)
    {
        return !LeadInChoices.Contains(leadIn)
            ? throw new ArgumentOutOfRangeException(nameof(leadIn), leadIn, "A lead-in is 0, 3, 5 or 10 seconds.")
            : _repository.UpdateAsync(
                SET_LEAD_IN,
                unit =>
                {
                    unit.SaveLeadIn(leadIn);
                    return true;
                },
                cancellationToken);
    }

    /// <summary>Reads the setting Timer alerts.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The setting that the user set, or <see cref="TimerAlertMode.SoundAndVibration"/>.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read the setting.</exception>
    public Task<TimerAlertMode> GetTimerAlertAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(READ_TIMER_ALERT, static unit => unit.FindTimerAlert() ?? TimerAlertMode.SoundAndVibration, cancellationToken);
    }

    /// <summary>Saves the setting Timer alerts.</summary>
    /// <param name="mode">The setting.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the store saved the setting.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is not one of the defined modes.</exception>
    /// <exception cref="WorkoutStoreException">The store could not write the setting.</exception>
    public Task SetTimerAlertAsync(TimerAlertMode mode, CancellationToken cancellationToken)
    {
        return !Enum.IsDefined(mode)
            ? throw new ArgumentOutOfRangeException(nameof(mode), mode, "A timer alert setting is not a defined value.")
            : _repository.UpdateAsync(
                SET_TIMER_ALERT,
                unit =>
                {
                    unit.SaveTimerAlert(mode);
                    return true;
                },
                cancellationToken);
    }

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
        return _repository.ReadAsync(READ_DISPLAY_UNITS, static unit => unit.FindDisplayUnits() ?? DisplayUnits.Default, cancellationToken);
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

    /// <summary>Reads the heart rate zone settings.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The settings that the user saved, or <see cref="ZoneSettings.Default"/>.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<ZoneSettings> GetZoneSettingsAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(READ_ZONE_SETTINGS, static unit => unit.FindZoneSettings() ?? ZoneSettings.Default, cancellationToken);
    }

    /// <summary>
    /// Changes the heart rate zone settings. They apply to the workouts that start later. A workout keeps the zone snapshot
    /// of its start until the user recalculates it.
    /// </summary>
    /// <param name="settings">The new settings.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>A task that completes when the store committed the change.</returns>
    /// <exception cref="ArgumentNullException">The settings are null.</exception>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task SetZoneSettingsAsync(ZoneSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return _repository.UpdateAsync(
            SET_ZONE_SETTINGS,
            unit =>
            {
                unit.SaveZoneSettings(settings);
                return true;
            },
            cancellationToken);
    }
}
