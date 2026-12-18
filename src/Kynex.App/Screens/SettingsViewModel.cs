using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Backup;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// Settings, the third tab: the heart rate sensor and heart rate zones, the data, the updates, and the version. Kynex shows metric
/// units only, so Settings has no unit choice.
/// </summary>
internal sealed class SettingsViewModel : Screen
{
    private const string DATABASE_MIME_TYPE = "application/vnd.sqlite3";
    private static readonly TimeSpan s_restStep = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_restLongest = TimeSpan.FromMinutes(10);

    private TimeSpan _rest = TrainingSettingsCommands.ShippedRestDefault;
    private TimeSpan _leadIn = TrainingSettingsCommands.ShippedLeadIn;
    private TimerAlertMode _alertMode = TimerAlertMode.SoundAndVibration;

    /// <summary>Initializes a new instance of the <see cref="SettingsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public SettingsViewModel(ScreenContext context)
        : base(context)
    {
        IncreaseRestCommand = new AsyncCommand(() => StepRestAsync(s_restStep), () => _rest < s_restLongest);
        DecreaseRestCommand = new AsyncCommand(() => StepRestAsync(-s_restStep), () => _rest > TimeSpan.Zero);
        IncreaseLeadInCommand = new AsyncCommand(() => StepLeadInAsync(1), () => LeadInIndex() < TrainingSettingsCommands.LeadInChoices.Count - 1);
        DecreaseLeadInCommand = new AsyncCommand(() => StepLeadInAsync(-1), () => LeadInIndex() > 0);
        SelectAlertSoundAndVibrationCommand = new AsyncCommand(() => SelectAlertAsync(TimerAlertMode.SoundAndVibration));
        SelectAlertVibrationCommand = new AsyncCommand(() => SelectAlertAsync(TimerAlertMode.Vibration));
        SelectAlertOffCommand = new AsyncCommand(() => SelectAlertAsync(TimerAlertMode.Off));
        OpenSensorsCommand = new AsyncCommand(Context.Navigator.ShowSensorsAsync);
        OpenZonesCommand = new AsyncCommand(Context.Navigator.ShowZonesAsync);
        OpenBackupCommand = new AsyncCommand(Context.Navigator.ShowBackupAsync, () => HasBackup);
        ExportDatabaseCommand = new AsyncCommand(AskExportDatabase, () => HasBackup);
        Updates = context.Services.Updates is { } updater ? new UpdatePanel(context, updater) : null;
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets the global rest default after a set, as m:ss.</summary>
    public string RestText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the get-ready time before a timed set, such as "3 s".</summary>
    public string LeadInText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the command that picks the next longer get-ready time.</summary>
    public AsyncCommand IncreaseLeadInCommand { get; }

    /// <summary>Gets the command that picks the next shorter get-ready time.</summary>
    public AsyncCommand DecreaseLeadInCommand { get; }

    /// <summary>Gets a value indicating whether the timer alerts give sound and vibration.</summary>
    public bool IsAlertSoundAndVibration => _alertMode == TimerAlertMode.SoundAndVibration;

    /// <summary>Gets a value indicating whether the timer alerts give vibration only.</summary>
    public bool IsAlertVibration => _alertMode == TimerAlertMode.Vibration;

    /// <summary>Gets a value indicating whether the timer alerts are off.</summary>
    public bool IsAlertOff => _alertMode == TimerAlertMode.Off;

    /// <summary>Gets the command that chooses sound and vibration for the timer alerts.</summary>
    public AsyncCommand SelectAlertSoundAndVibrationCommand { get; }

    /// <summary>Gets the command that chooses vibration only for the timer alerts.</summary>
    public AsyncCommand SelectAlertVibrationCommand { get; }

    /// <summary>Gets the command that turns the timer alerts off.</summary>
    public AsyncCommand SelectAlertOffCommand { get; }

    /// <summary>Gets a value indicating whether the status reports a success, so it shows with the success icon.</summary>
    public bool StatusIsSuccess
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command that adds 15 seconds to the rest default.</summary>
    public AsyncCommand IncreaseRestCommand { get; }

    /// <summary>Gets the command that takes 15 seconds from the rest default.</summary>
    public AsyncCommand DecreaseRestCommand { get; }

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }

    /// <summary>Gets the command that opens the heart rate zone settings.</summary>
    public AsyncCommand OpenZonesCommand { get; }

    /// <summary>Gets the command that opens the backup screen.</summary>
    public AsyncCommand OpenBackupCommand { get; }

    /// <summary>Gets the command that asks before it exports the database.</summary>
    public AsyncCommand ExportDatabaseCommand { get; }

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnPropertyChanged(nameof(HasOverlay));
                OnPropertyChanged(nameof(ShowsScreen));
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets a value indicating whether the settings show: no question covers them.</summary>
    public bool ShowsScreen => !HasOverlay;

    /// <inheritdoc/>
    public override bool HasOverlay => Confirmation is not null;

    /// <summary>Gets a value indicating whether the host has a backup, so Settings shows its entry.</summary>
    public bool HasBackup => Context.Services.Backup is not null;

    /// <summary>Gets the Updates group, or null when the host has no updater.</summary>
    public UpdatePanel? Updates { get; }

    /// <summary>Gets a value indicating whether the host has an updater, so Settings shows the Updates group.</summary>
    public bool HasUpdates => Updates is not null;

    /// <summary>Gets a value indicating whether the app knows its version, so Settings shows it.</summary>
    public bool HasVersion => Context.Services.Version.Length > 0;

    /// <summary>Gets the version of the app, as text.</summary>
    public string VersionText => Context.Formatter.Format(TextKey.ABOUT_VERSION, Context.Services.Version);

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            ShowRest(await Context.Services.Settings.GetRestDefaultAsync(ScreenContext.NoCancel).ConfigureAwait(true));
            ShowLeadIn(await Context.Services.Settings.GetLeadInAsync(ScreenContext.NoCancel).ConfigureAwait(true));
            ShowAlert(await Context.Services.Settings.GetTimerAlertAsync(ScreenContext.NoCancel).ConfigureAwait(true));
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    /// <inheritdoc/>
    public override void Tick()
    {
        Updates?.Refresh();
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is null)
        {
            return false;
        }

        Confirmation = null;
        return true;
    }

    private void ShowRest(TimeSpan rest)
    {
        _rest = rest;
        RestText = Context.Formatter.Duration(rest);
        IncreaseRestCommand.RaiseCanExecuteChanged();
        DecreaseRestCommand.RaiseCanExecuteChanged();
    }

    private int LeadInIndex()
    {
        return TrainingSettingsCommands.LeadInChoices.ToList().IndexOf(_leadIn);
    }

    private void ShowLeadIn(TimeSpan leadIn)
    {
        _leadIn = leadIn;
        LeadInText = Context.Formatter.Format(TextKey.LEAD_IN_VALUE, Context.Formatter.Count((int)leadIn.TotalSeconds));
        IncreaseLeadInCommand.RaiseCanExecuteChanged();
        DecreaseLeadInCommand.RaiseCanExecuteChanged();
    }

    private void ShowAlert(TimerAlertMode mode)
    {
        _alertMode = mode;
        Context.Services.TimerAlerts.Mode = mode;

        // A tap on the chosen button toggles it on screen, so each property says its state again.
        OnPropertyChanged(nameof(IsAlertSoundAndVibration));
        OnPropertyChanged(nameof(IsAlertVibration));
        OnPropertyChanged(nameof(IsAlertOff));
    }

    private async Task SelectAlertAsync(TimerAlertMode mode)
    {
        try
        {
            await Context.Services.Settings.SetTimerAlertAsync(mode, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
            ShowAlert(_alertMode);
            return;
        }

        Status = null;
        ShowAlert(mode);
    }

    private async Task StepLeadInAsync(int direction)
    {
        TimeSpan next = TrainingSettingsCommands.LeadInChoices[LeadInIndex() + direction];
        try
        {
            await Context.Services.Settings.SetLeadInAsync(next, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
            return;
        }

        Status = null;
        ShowLeadIn(next);
    }

    private async Task StepRestAsync(TimeSpan change)
    {
        TimeSpan next = TimeSpan.FromTicks(Math.Clamp((_rest + change).Ticks, 0, s_restLongest.Ticks));
        try
        {
            await Context.Services.Settings.SetRestDefaultAsync(next, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
            return;
        }

        Status = null;
        ShowRest(next);
    }

    private Task AskExportDatabase()
    {
        Status = null;
        StatusIsSuccess = false;
        Confirmation = Confirmation.Plain(
            Context.Formatter.Format(TextKey.EXPORT_DATABASE_TITLE),
            Context.Formatter.Format(TextKey.EXPORT_DATABASE_MESSAGE),
            Context.Formatter.Format(TextKey.EXPORT_DATABASE_CONFIRM),
            Context.Formatter.Format(TextKey.CANCEL),
            () => Confirmation = null,
            ExportDatabaseAsync);
        return Task.CompletedTask;
    }

    private async Task ExportDatabaseAsync()
    {
        BackupServices backup = Context.Services.Backup!;
        string name = Context.Formatter.Format(TextKey.EXPORT_DATABASE_FILE_NAME, Context.Services.Clock.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Stream? output = await backup.Files.CreateAsync(name, DATABASE_MIME_TYPE, ScreenContext.NoCancel).ConfigureAwait(true);
        if (output is null)
        {
            return;
        }

        BackupFailure failure;
        await using (output.ConfigureAwait(true))
        {
            failure = await backup.Commands.ExportDatabaseAsync(output, ScreenContext.NoCancel).ConfigureAwait(true);
        }

        Status = Context.Formatter.Format(failure == BackupFailure.None ? TextKey.EXPORT_DATABASE_DONE : TextKey.EXPORT_DATABASE_FAILED);
        StatusIsSuccess = failure == BackupFailure.None;
    }
}
