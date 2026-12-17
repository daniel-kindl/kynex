using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// Settings: the heart rate sensor, heart rate zones and backup. Home opens it, so Home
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
        OpenZonesCommand = new AsyncCommand(Context.Navigator.ShowZonesAsync);
        OpenBackupCommand = new AsyncCommand(Context.Navigator.ShowBackupAsync, () => HasBackup);
    }

    /// <summary>Gets the command that goes back to Home.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }

    /// <summary>Gets the command that opens the heart rate zone settings.</summary>
    public AsyncCommand OpenZonesCommand { get; }

    /// <summary>Gets the command that opens the backup screen.</summary>
    public AsyncCommand OpenBackupCommand { get; }

    /// <summary>Gets a value indicating whether the host has a backup, so Settings shows its entry.</summary>
    public bool HasBackup => Context.Services.Backup is not null;

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        return Task.CompletedTask;
    }
}
