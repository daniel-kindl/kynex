using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>Workouts: start a routine or a free workout, or repeat the newest finished workout.</summary>
internal sealed class WorkoutsViewModel : Screen
{
    private Guid? _lastSessionId;

    /// <summary>Initializes a new instance of the <see cref="WorkoutsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public WorkoutsViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand();
        RepeatLastCommand = new AsyncCommand(RepeatLastAsync, () => _lastSessionId is not null);
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets the routines in name order.</summary>
    public ObservableCollection<RoutineItem> Routines { get; } = [];

    /// <summary>Gets a value indicating whether the user has no routine.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command that starts a free workout.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <summary>Gets the command that repeats the newest finished workout.</summary>
    public AsyncCommand RepeatLastCommand { get; }

    /// <summary>Gets a value indicating whether a finished workout exists, so the user can repeat it.</summary>
    public bool HasLastWorkout => _lastSessionId is not null;

    /// <summary>Gets the date and the size of the newest finished workout.</summary>
    public string LastWorkoutText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the accessible name of the repeat action, with the date of the workout.</summary>
    public string RepeatLastName
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            IReadOnlyList<WorkoutSession> completed = await Context.Services.Sessions.ListCompletedAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            SetLast(completed.Count > 0 ? completed[0] : null);
            IReadOnlyList<Routine> routines = await Context.Services.Routines.ListAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Routines.Clear();
            foreach (Routine routine in routines)
            {
                Guid routineId = routine.Id;
                Routines.Add(new RoutineItem(
                    routineId,
                    routine.Name,
                    Context.Formatter.Format(TextKey.ROUTINE_SIZE, Context.Formatter.Count(routine.Activities.Count)),
                    new AsyncCommand(async () => Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.StartFromRoutineAsync(routineId, ScreenContext.NoCancel), Context).ConfigureAwait(true))));
            }

            IsEmpty = Routines.Count == 0;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private void SetLast(WorkoutSession? session)
    {
        _lastSessionId = session?.Id;
        string date = session is null ? string.Empty : SessionText.Date(Context, session);
        LastWorkoutText = session is null ? string.Empty : Context.Formatter.Format(TextKey.LAST_WORKOUT, date, SessionText.Size(Context, session));
        RepeatLastName = session is null ? string.Empty : Context.Formatter.Format(TextKey.REPEAT_LAST_NAME, date);
        OnPropertyChanged(nameof(HasLastWorkout));
        RepeatLastCommand.RaiseCanExecuteChanged();
    }

    private async Task RepeatLastAsync()
    {
        if (_lastSessionId is { } sessionId)
        {
            Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.RepeatAsync(sessionId, ScreenContext.NoCancel), Context).ConfigureAwait(true);
        }
    }
}
