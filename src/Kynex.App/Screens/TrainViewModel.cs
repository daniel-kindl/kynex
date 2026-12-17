using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// Train: resume the open workout, start a free workout, start a routine with one tap, edit or create a routine, or
/// repeat the newest finished workout.
/// </summary>
internal sealed class TrainViewModel : Screen
{
    private Guid? _openSessionId;
    private Guid? _lastSessionId;
    private Guid? _focusRoutineId;

    /// <summary>Initializes a new instance of the <see cref="TrainViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public TrainViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand(() => _openSessionId is null);
        ResumeCommand = new AsyncCommand(ResumeAsync, () => _openSessionId is not null);
        FinishCommand = new AsyncCommand(() => EndAsync(WorkoutEnd.Finish), () => IsRecovering);
        DiscardCommand = new AsyncCommand(() => EndAsync(WorkoutEnd.Discard), () => IsRecovering);
        RepeatLastCommand = new AsyncCommand(RepeatLastAsync, () => _lastSessionId is not null && _openSessionId is null);
        NameSheet = new RoutineNameSheet(context, OnOverlayChanged);
        NewRoutineCommand = new AsyncCommand(AskNameAsync);
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets a value indicating whether a workout is active or paused.</summary>
    public bool HasOpenWorkout => _openSessionId is not null;

    /// <summary>Gets a value indicating whether no workout is open, so a new one can start.</summary>
    public bool CanStart => _openSessionId is null;

    /// <summary>
    /// Gets a value indicating whether the open workout does not record, because the process ended (AC-020). Train then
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

    /// <summary>Gets the command that starts a free workout.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <summary>Gets the command that opens the open workout.</summary>
    public AsyncCommand ResumeCommand { get; }

    /// <summary>Gets the routines in name order.</summary>
    public ObservableCollection<RoutineItem> Routines { get; } = [];

    /// <summary>Gets a value indicating whether the user has no routine.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    }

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

    /// <summary>Gets a value indicating whether a finished workout exists and no workout is open, so the user can repeat it.</summary>
    public bool CanRepeat => _lastSessionId is not null && _openSessionId is null;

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
        // The open workout, the last workout and the routines are read apart, so that a failed read of one still shows the others.
        try
        {
            WorkoutSession? open = await Context.Services.Sessions.FindOpenAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            SetOpen(open);
            await SetRecoveryAsync(open).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }

        try
        {
            SetLast(await Context.Services.Sessions.FindNewestCompletedAsync(ScreenContext.NoCancel).ConfigureAwait(true));
        }
        catch (WorkoutStoreException)
        {
            SetLast(session: null);
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }

        await ReadRoutinesAsync().ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        return NameSheet.Close();
    }

    private async Task ReadRoutinesAsync()
    {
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
                    new AsyncCommand(() => StartRoutineAsync(routineId), () => _openSessionId is null),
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

    private async Task StartRoutineAsync(Guid routineId)
    {
        Status = await StartAsync(() => Context.Services.Sessions.StartFromRoutineAsync(routineId, ScreenContext.NoCancel), Context).ConfigureAwait(true);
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
        OnPropertyChanged(nameof(CanRepeat));
        RepeatLastCommand.RaiseCanExecuteChanged();
    }

    private async Task RepeatLastAsync()
    {
        if (_lastSessionId is { } sessionId)
        {
            Status = await StartAsync(() => Context.Services.Sessions.RepeatAsync(sessionId, ScreenContext.NoCancel), Context).ConfigureAwait(true);
        }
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
        OnPropertyChanged(nameof(CanRepeat));
        StartFreeCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
        RepeatLastCommand.RaiseCanExecuteChanged();
        foreach (RoutineItem routine in Routines)
        {
            routine.StartCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Shows recovery when the open workout does not record, with the time of its last ledger entry.</summary>
    /// <param name="open">The open session, or null.</param>
    /// <returns>A task that completes when Train shows it.</returns>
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
