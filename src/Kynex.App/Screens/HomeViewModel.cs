using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Core.Updates;

namespace Kynex.App.Screens;

/// <summary>Home: start or resume a workout, and choose the display units.</summary>
internal sealed class HomeViewModel : Screen
{
    private Guid? _openSessionId;
    private DisplayUnits _units = DisplayUnits.Default;
    private bool _isSavingUnits;
    private UpdateSnapshot? _update;

    /// <summary>Initializes a new instance of the <see cref="HomeViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HomeViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand(() => _openSessionId is null);
        ResumeCommand = new AsyncCommand(ResumeAsync, () => _openSessionId is not null);
        FinishCommand = new AsyncCommand(() => EndAsync(WorkoutEnd.Finish), () => IsRecovering);
        DiscardCommand = new AsyncCommand(() => EndAsync(WorkoutEnd.Discard), () => IsRecovering);
        ChooseRoutineCommand = new AsyncCommand(() => Context.Navigator.ShowTabAsync(Tab.Workouts));
        OpenSensorsCommand = new AsyncCommand(Context.Navigator.ShowSensorsAsync);
        OpenScheduleCommand = new AsyncCommand(Context.Navigator.ShowScheduleAsync);
        OpenBackupCommand = new AsyncCommand(Context.Navigator.ShowBackupAsync);
        Planned = new PlannedTodayPanel(context, status => Status = status, () => OnPropertyChanged(nameof(ShowsPlanned)));
        UseKilogramsCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Weight = WeightUnit.Kilograms }), CanSaveUnits);
        UsePoundsCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Weight = WeightUnit.Pounds }), CanSaveUnits);
        UseKilometresCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Distance = DistanceUnit.Kilometres }), CanSaveUnits);
        UseMilesCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Distance = DistanceUnit.Miles }), CanSaveUnits);
        OpenUpdatesCommand = new AsyncCommand(Context.Navigator.ShowUpdatesAsync, () => HasUpdates);
        DismissUpdateCommand = new AsyncCommand(DismissUpdateAsync, () => IsUpdateBannerVisible);
        RefreshUpdate();
        HealthConnect = new HealthConnectPanel(context);
    }

    /// <summary>Gets a value indicating whether the app has an updater, so Home offers the update screen.</summary>
    public bool HasUpdates => Context.Services.Updates is not null;

    /// <summary>
    /// Gets a value indicating whether the update banner shows: a newer version is offered, and the user did not dismiss
    /// it (AC-045). The banner never blocks a workout action.
    /// </summary>
    public bool IsUpdateBannerVisible
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                DismissUpdateCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets the text of the update banner.</summary>
    public string UpdateBannerText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the command that opens the update screen.</summary>
    public AsyncCommand OpenUpdatesCommand { get; }

    /// <summary>Gets the command that hides the banner for the version that it shows.</summary>
    public AsyncCommand DismissUpdateCommand { get; }

    /// <summary>Gets the Health Connect line.</summary>
    public HealthConnectPanel HealthConnect { get; }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets a value indicating whether a workout is active or paused.</summary>
    public bool HasOpenWorkout => _openSessionId is not null;

    /// <summary>Gets a value indicating whether no workout is open, so a new one can start.</summary>
    public bool CanStart => _openSessionId is null;

    /// <summary>
    /// Gets a value indicating whether the open workout does not record, because the process ended (AC-020). Home then
    /// offers Resume, Finish and Discard.
    /// </summary>
    public bool IsRecovering
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets when Kynex stopped recording the unfinished workout.</summary>
    public string RecoveryText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the command that asks to finish the unfinished workout.</summary>
    public AsyncCommand FinishCommand { get; }

    /// <summary>Gets the command that asks to discard the unfinished workout.</summary>
    public AsyncCommand DiscardCommand { get; }

    /// <summary>Gets the start time and the size of the open workout.</summary>
    public string OpenWorkoutText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether weights show in pounds.</summary>
    public bool UsePounds => _units.Weight == WeightUnit.Pounds;

    /// <summary>Gets a value indicating whether weights show in kilograms.</summary>
    public bool UseKilograms => !UsePounds;

    /// <summary>Gets a value indicating whether distances show in miles.</summary>
    public bool UseMiles => _units.Distance == DistanceUnit.Miles;

    /// <summary>Gets a value indicating whether distances show in kilometres.</summary>
    public bool UseKilometres => !UseMiles;

    /// <summary>Gets the routines that the weekly schedule plans for today.</summary>
    public PlannedTodayPanel Planned { get; }

    /// <summary>Gets a value indicating whether the planned routines show: a routine is planned and no workout is open.</summary>
    public bool ShowsPlanned => Planned.HasItems && CanStart;

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }

    /// <summary>Gets the command that opens the weekly schedule.</summary>
    public AsyncCommand OpenScheduleCommand { get; }

    /// <summary>Gets the command that opens the backup screen.</summary>
    public AsyncCommand OpenBackupCommand { get; }

    /// <summary>Gets a value indicating whether the host has a backup, so Home shows its entry.</summary>
    public bool HasBackup => Context.Services.Backup is not null;

    /// <summary>Gets the command that shows weights in kilograms.</summary>
    public AsyncCommand UseKilogramsCommand { get; }

    /// <summary>Gets the command that shows weights in pounds.</summary>
    public AsyncCommand UsePoundsCommand { get; }

    /// <summary>Gets the command that shows distances in kilometres.</summary>
    public AsyncCommand UseKilometresCommand { get; }

    /// <summary>Gets the command that shows distances in miles.</summary>
    public AsyncCommand UseMilesCommand { get; }

    /// <summary>Gets the command that starts a free workout.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <summary>Gets the command that opens the open workout.</summary>
    public AsyncCommand ResumeCommand { get; }

    /// <summary>Gets the command that shows the routines.</summary>
    public AsyncCommand ChooseRoutineCommand { get; }

    /// <inheritdoc/>
    public override void Tick()
    {
        HealthConnect.Refresh();
        RefreshUpdate();
    }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        HealthConnect.Refresh();
        try
        {
            WorkoutSession? open = await Context.Services.Sessions.FindOpenAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            SetOpen(open);
            await SetRecoveryAsync(open).ConfigureAwait(true);
            SetUnits(await Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel).ConfigureAwait(true));
            await Planned.LoadAsync().ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private async Task DismissUpdateAsync()
    {
        if (Context.Services.Updates is { } updates)
        {
            await updates.DismissBannerAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            RefreshUpdate();
        }
    }

    private void RefreshUpdate()
    {
        UpdateSnapshot? snapshot = Context.Services.Updates?.Snapshot;
        if (ReferenceEquals(snapshot, _update))
        {
            return;
        }

        _update = snapshot;
        UpdateBannerText = snapshot?.Candidate is { } candidate
            ? Context.Formatter.Format(TextKey.UPDATE_AVAILABLE, candidate.Manifest.Version.ToString())
            : string.Empty;
        IsUpdateBannerVisible = snapshot?.IsBannerVisible == true;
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

    private void SetOpen(WorkoutSession? open)
    {
        _openSessionId = open?.Id;
        OpenWorkoutText = open is not null && SessionText.StartedAt(open) is { } started
            ? Context.Formatter.Format(
                TextKey.OPEN_WORKOUT,
                Context.Formatter.TimeOfDay(started, Context.TimeZone),
                SessionText.Size(Context, open))
            : string.Empty;
        OnPropertyChanged(nameof(HasOpenWorkout));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(ShowsPlanned));
        StartFreeCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Shows recovery when the open workout does not record, with the time of its last ledger entry.</summary>
    /// <param name="open">The open session, or null.</param>
    /// <returns>A task that completes when Home shows it.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read the ledger.</exception>
    private async Task SetRecoveryAsync(WorkoutSession? open)
    {
        bool recovering = open is not null && Context.Services.Recording.SessionId != open.Id;
        string text = string.Empty;
        if (recovering)
        {
            IReadOnlyList<HeartRateEntry> ledger = await Context.Services.HeartRate.ReadLedgerAsync(open!.Id, ScreenContext.NoCancel).ConfigureAwait(true);
            text = ledger.Count > 0
                ? Context.Formatter.Format(TextKey.RECOVERY_STOPPED_AT, Context.Formatter.TimeOfDay(ledger[^1].Receipt.Utc, Context.TimeZone))
                : Context.Formatter.Format(TextKey.RECOVERY_STOPPED);
        }

        RecoveryText = text;
        IsRecovering = recovering;
        FinishCommand.RaiseCanExecuteChanged();
        DiscardCommand.RaiseCanExecuteChanged();
    }

    private Task EndAsync(WorkoutEnd end)
    {
        return _openSessionId is { } sessionId ? Context.Navigator.ShowActiveAsync(sessionId, end) : Task.CompletedTask;
    }

    private Task ResumeAsync()
    {
        return _openSessionId is { } sessionId ? Context.Navigator.ShowActiveAsync(sessionId) : Task.CompletedTask;
    }

    /// <summary>Runs a start command and opens the workout that it gives, a new one or the one that is already open.</summary>
    /// <param name="start">The start command.</param>
    /// <param name="context">The screen context.</param>
    /// <returns>The status text when the start failed, or null.</returns>
    internal static async Task<string?> StartAsync(Func<Task<SessionCommandResult>> start, ScreenContext context)
    {
        try
        {
            SessionCommandResult result = await start().ConfigureAwait(true);
            if (result.Session is { IsOpen: true } session)
            {
                await context.Navigator.ShowActiveAsync(session.Id).ConfigureAwait(true);
                return null;
            }

            return context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
        }
        catch (WorkoutStoreException)
        {
            return context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
        }
    }
}
