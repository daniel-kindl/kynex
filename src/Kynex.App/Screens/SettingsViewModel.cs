using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;

namespace Kynex.App.Screens;

/// <summary>
/// Settings, the third tab: the heart rate sensor and heart rate zones, the data, and the version. Kynex shows metric
/// units only, so Settings has no unit choice.
/// </summary>
internal sealed class SettingsViewModel : Screen
{
    /// <summary>Initializes a new instance of the <see cref="SettingsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public SettingsViewModel(ScreenContext context)
        : base(context)
    {
        OpenSensorsCommand = new AsyncCommand(Context.Navigator.ShowSensorsAsync);
        OpenZonesCommand = new AsyncCommand(Context.Navigator.ShowZonesAsync);
        OpenBackupCommand = new AsyncCommand(Context.Navigator.ShowBackupAsync, () => HasBackup);
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }

    /// <summary>Gets the command that opens the heart rate zone settings.</summary>
    public AsyncCommand OpenZonesCommand { get; }

    /// <summary>Gets the command that opens the backup screen.</summary>
    public AsyncCommand OpenBackupCommand { get; }

    /// <summary>Gets a value indicating whether the host has a backup, so Settings shows its entry.</summary>
    public bool HasBackup => Context.Services.Backup is not null;

    /// <summary>Gets a value indicating whether the app knows its version, so Settings shows it.</summary>
    public bool HasVersion => Context.Services.Version.Length > 0;

    /// <summary>Gets the version of the app, as text.</summary>
    public string VersionText => Context.Formatter.Format(TextKey.ABOUT_VERSION, Context.Services.Version);

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        return Task.CompletedTask;
    }
}
