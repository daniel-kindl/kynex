using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// Settings: the weekly schedule, the heart rate sensor, Health Connect, backup and app updates. Home opens it, so Home
/// keeps only the workout actions. Kynex shows metric units only, so Settings has no unit choice.
/// </summary>
internal sealed class SettingsViewModel : Screen
{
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

    /// <inheritdoc/>
    public override void Tick()
    {
        HealthConnect.Refresh();
    }

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        HealthConnect.Refresh();
        return Task.CompletedTask;
    }
}
