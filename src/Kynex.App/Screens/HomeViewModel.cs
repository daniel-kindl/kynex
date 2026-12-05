using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>Home: start or resume a workout, and choose the display units.</summary>
internal sealed class HomeViewModel : Screen
{
    private Guid? _openSessionId;
    private DisplayUnits _units = DisplayUnits.Default;
    private bool _isSavingUnits;

    /// <summary>Initializes a new instance of the <see cref="HomeViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HomeViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand(() => _openSessionId is null);
        ResumeCommand = new AsyncCommand(ResumeAsync, () => _openSessionId is not null);
        ChooseRoutineCommand = new AsyncCommand(() => Context.Navigator.ShowTabAsync(Tab.Workouts));
        OpenSensorsCommand = new AsyncCommand(Context.Navigator.ShowSensorsAsync);
        UseKilogramsCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Weight = WeightUnit.Kilograms }), CanSaveUnits);
        UsePoundsCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Weight = WeightUnit.Pounds }), CanSaveUnits);
        UseKilometresCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Distance = DistanceUnit.Kilometres }), CanSaveUnits);
        UseMilesCommand = new AsyncCommand(() => SaveUnitsAsync(_units with { Distance = DistanceUnit.Miles }), CanSaveUnits);
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets a value indicating whether a workout is active or paused.</summary>
    public bool HasOpenWorkout => _openSessionId is not null;

    /// <summary>Gets a value indicating whether no workout is open, so a new one can start.</summary>
    public bool CanStart => _openSessionId is null;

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

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }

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
    public override async Task ActivateAsync()
    {
        try
        {
            WorkoutSession? open = await Context.Services.Sessions.FindOpenAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            SetOpen(open);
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
        StartFreeCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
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
