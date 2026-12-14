using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>Workouts: start a routine or a free workout, or repeat the newest finished workout.</summary>
internal sealed class WorkoutsViewModel : Screen
{
    private Guid? _lastSessionId;
    private Guid? _focusRoutineId;

    /// <summary>Initializes a new instance of the <see cref="WorkoutsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public WorkoutsViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand();
        RepeatLastCommand = new AsyncCommand(RepeatLastAsync, () => _lastSessionId is not null);
        NameSheet = new RoutineNameSheet(context, OnOverlayChanged);
        NewRoutineCommand = new AsyncCommand(AskNameAsync);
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

    /// <summary>Gets the command that asks for a name and creates a routine.</summary>
    public AsyncCommand NewRoutineCommand { get; }

    /// <summary>Gets the sheet that asks for the name of a new routine.</summary>
    public RoutineNameSheet NameSheet { get; }

    /// <summary>Gets a value indicating whether the list shows: the name sheet does not cover it.</summary>
    public bool ShowsList => !HasOverlay;

    /// <inheritdoc/>
    public override bool HasOverlay => NameSheet.IsOpen;

    /// <summary>Gets the row of the routine that the user opened last, so the focus returns to it after back.</summary>
    public override object? FocusTarget => Routines.FirstOrDefault(item => item.RoutineId == _focusRoutineId);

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
        // The last workout and the routines are read apart, so that a failed read of one still shows the other.
        try
        {
            SetLast(await Context.Services.Sessions.FindNewestCompletedAsync(ScreenContext.NoCancel).ConfigureAwait(true));
        }
        catch (WorkoutStoreException)
        {
            SetLast(session: null);
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }

        try
        {
            IReadOnlyList<Routine> routines = await Context.Services.Routines.ListAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Routines.Clear();
            foreach (Routine routine in routines)
            {
                Guid routineId = routine.Id;
                Routines.Add(new RoutineItem(
                    routineId,
                    routine.Name,
                    Context.Formatter.Format(TextKey.ROUTINE_SIZE, Context.Formatter.Count(routine.Activities.Count)),
                    new AsyncCommand(async () => Status = await HomeViewModel.StartAsync(() => Context.Services.Sessions.StartFromRoutineAsync(routineId, ScreenContext.NoCancel), Context).ConfigureAwait(true)),
                    Context.Formatter.Format(TextKey.EDIT_ROUTINE_NAME, routine.Name),
                    new AsyncCommand(() => EditAsync(routineId))));
            }

            IsEmpty = Routines.Count == 0;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        return NameSheet.Close();
    }

    private void OnOverlayChanged()
    {
        OnPropertyChanged(nameof(HasOverlay));
        OnPropertyChanged(nameof(ShowsList));
    }

    private Task EditAsync(Guid routineId)
    {
        _focusRoutineId = routineId;
        return Context.Navigator.ShowRoutineEditorAsync(routineId);
    }

    private Task AskNameAsync()
    {
        NameSheet.Show(Context.Formatter.Format(TextKey.NEW_ROUTINE), Context.Formatter.Format(TextKey.CREATE_ROUTINE), string.Empty, CreateAsync);
        return Task.CompletedTask;
    }

    /// <summary>Creates an empty routine and opens it in the editor.</summary>
    /// <param name="name">The name of the routine.</param>
    /// <returns>Null when the store created the routine, else the text of the error.</returns>
    private async Task<string?> CreateAsync(string name)
    {
        Guid routineId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        RoutineCommandOutcome outcome = (await Context.Services.Routines.CreateAsync(routineId, name, ScreenContext.NoCancel).ConfigureAwait(true)).Outcome;
        string? error = RoutineStatus.For(Context, outcome);
        if (error is null)
        {
            _ = NameSheet.Close();
            await EditAsync(routineId).ConfigureAwait(true);
        }

        return error;
    }

    private void SetLast(WorkoutSession? session)
    {
        _lastSessionId = session?.Id;
        string date = session is null ? string.Empty : SessionText.ShortDate(Context, session);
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
