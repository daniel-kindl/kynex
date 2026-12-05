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

    /// <summary>Initializes a new instance of the <see cref="HomeViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HomeViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = new AsyncCommand(StartFreeAsync, () => _openSessionId is null);
        ResumeCommand = new AsyncCommand(ResumeAsync, () => _openSessionId is not null);
        ChooseRoutineCommand = new AsyncCommand(() => Context.Navigator.ShowTabAsync(Tab.Workouts));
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

    /// <summary>Gets a value indicating whether distances show in miles.</summary>
    public bool UseMiles => _units.Distance == DistanceUnit.Miles;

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

    /// <summary>Shows weights in pounds or in kilograms.</summary>
    /// <param name="usePounds">True for pounds.</param>
    /// <returns>A task that completes when the store has the choice.</returns>
    public Task SetUsePoundsAsync(bool usePounds)
    {
        return SaveUnitsAsync(_units with { Weight = usePounds ? WeightUnit.Pounds : WeightUnit.Kilograms });
    }

    /// <summary>Shows distances in miles or in kilometres.</summary>
    /// <param name="useMiles">True for miles.</param>
    /// <returns>A task that completes when the store has the choice.</returns>
    public Task SetUseMilesAsync(bool useMiles)
    {
        return SaveUnitsAsync(_units with { Distance = useMiles ? DistanceUnit.Miles : DistanceUnit.Kilometres });
    }

    private async Task SaveUnitsAsync(DisplayUnits units)
    {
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
    }

    private void SetUnits(DisplayUnits units)
    {
        _units = units;
        OnPropertyChanged(nameof(UsePounds));
        OnPropertyChanged(nameof(UseMiles));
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

    private async Task StartFreeAsync()
    {
        Status = await StartAsync(() => Context.Services.Sessions.StartAsync(ScreenContext.NoCancel), Context).ConfigureAwait(true);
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
