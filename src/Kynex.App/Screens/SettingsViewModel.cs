using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// Settings: the weekly schedule, the heart rate sensor, the display units, Health Connect, backup and app updates.
/// Home opens it, so Home keeps only the workout actions.
/// </summary>
internal sealed class SettingsViewModel : Screen
{
    private DisplayUnits _units = DisplayUnits.Default;
    private bool _isSavingUnits;

    /// <summary>Initializes a new instance of the <see cref="SettingsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public SettingsViewModel(ScreenContext context)
        : base(context)
    {
        BackCommand = CreateBackCommand();
        OpenSensorsCommand = new AsyncCommand(Context.Navigator.ShowSensorsAsync);
        OpenScheduleCommand = new AsyncCommand(Context.Navigator.ShowScheduleAsync);
        OpenBackupCommand = new AsyncCommand(Context.Navigator.ShowBackupAsync, () => HasBackup);
        OpenUpdatesCommand = new AsyncCommand(Context.Navigator.ShowUpdatesAsync, () => HasUpdates);
        UseKilogramsCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Weight = WeightUnit.Kilograms }), CanSaveUnits);
        UsePoundsCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Weight = WeightUnit.Pounds }), CanSaveUnits);
        UseKilometresCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Distance = DistanceUnit.Kilometres }), CanSaveUnits);
        UseMilesCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Distance = DistanceUnit.Miles }), CanSaveUnits);
        HealthConnect = new HealthConnectPanel(context);
    }

    /// <summary>Gets the command that goes back to Home.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }

    /// <summary>Gets the command that opens the weekly schedule.</summary>
    public AsyncCommand OpenScheduleCommand { get; }

    /// <summary>Gets the command that opens the backup screen.</summary>
    public AsyncCommand OpenBackupCommand { get; }

    /// <summary>Gets the command that opens the update screen.</summary>
    public AsyncCommand OpenUpdatesCommand { get; }

    /// <summary>Gets a value indicating whether the host has a backup, so Settings shows its entry.</summary>
    public bool HasBackup => Context.Services.Backup is not null;

    /// <summary>Gets a value indicating whether the app has an updater, so Settings shows its entry.</summary>
    public bool HasUpdates => Context.Services.Updates is not null;

    /// <summary>Gets a value indicating whether the data group has an entry.</summary>
    public bool HasDataEntries => HasBackup || HasUpdates;

    /// <summary>Gets the Health Connect state.</summary>
    public HealthConnectPanel HealthConnect { get; }

    /// <summary>Gets a value indicating whether weights show in pounds.</summary>
    public bool UsePounds => _units.Weight == WeightUnit.Pounds;

    /// <summary>Gets a value indicating whether weights show in kilograms.</summary>
    public bool UseKilograms => !UsePounds;

    /// <summary>Gets a value indicating whether distances show in miles.</summary>
    public bool UseMiles => _units.Distance == DistanceUnit.Miles;

    /// <summary>Gets a value indicating whether distances show in kilometres.</summary>
    public bool UseKilometres => !UseMiles;

    /// <summary>Gets the command that shows weights in kilograms.</summary>
    public AsyncCommand UseKilogramsCommand { get; }

    /// <summary>Gets the command that shows weights in pounds.</summary>
    public AsyncCommand UsePoundsCommand { get; }

    /// <summary>Gets the command that shows distances in kilometres.</summary>
    public AsyncCommand UseKilometresCommand { get; }

    /// <summary>Gets the command that shows distances in miles.</summary>
    public AsyncCommand UseMilesCommand { get; }

    /// <inheritdoc/>
    public override void Tick()
    {
        HealthConnect.Refresh();
    }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        HealthConnect.Refresh();
        try
        {
            SetUnits(await Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel).ConfigureAwait(true));
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private bool CanSaveUnits()
    {
        return !_isSavingUnits;
    }

    /// <summary>Saves a unit choice. One choice saves at a time, so a fast second tap cannot store an older choice last.</summary>
    /// <param name="units">The new display units.</param>
    /// <returns>A task that completes when the store has the choice.</returns>
    private async Task SaveUnitsAsync(DisplayUnits units)
    {
        SetSavingUnits(saving: true);
        try
        {
            await Context.Services.Settings.SetDisplayUnitsAsync(units, ScreenContext.NoCancel).ConfigureAwait(true);
            SetUnits(units);
            Status = null;
        }
        catch (WorkoutStoreException)
        {
            SetUnits(_units);
            Status = Context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
        }
        finally
        {
            SetSavingUnits(saving: false);
        }
    }

    private void SetSavingUnits(bool saving)
    {
        _isSavingUnits = saving;
        UseKilogramsCommand.RaiseCanExecuteChanged();
        UsePoundsCommand.RaiseCanExecuteChanged();
        UseKilometresCommand.RaiseCanExecuteChanged();
        UseMilesCommand.RaiseCanExecuteChanged();
    }

    private void SetUnits(DisplayUnits units)
    {
        _units = units;
        OnPropertyChanged(nameof(UsePounds));
        OnPropertyChanged(nameof(UseKilograms));
        OnPropertyChanged(nameof(UseMiles));
        OnPropertyChanged(nameof(UseKilometres));
    }
}
