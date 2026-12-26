using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The back stack of the screens. Train is the root. Each other tab, the active workout and the summary sit
/// directly on Train, so back from them goes to Train. A detail, and a screen that Settings opens, sit on the screen that
/// opened it. Back never ends or discards a workout.
/// </summary>
internal sealed class Navigator : ObservableObject
{
    private readonly List<Screen> _stack = [];

    /// <summary>Gets the screen that shows.</summary>
    public Screen Current => _stack[^1];

    /// <summary>
    /// Gets a value indicating whether the navigator handles back: an overlay shows or a screen is under the current one.
    /// </summary>
    public bool CanGoBack => Current.HasOverlay || _stack.Count > 1;

    /// <summary>Gets the selected tab of the bottom navigation.</summary>
    public Tab SelectedTab
    {
        get;
        private set => SetProperty(ref field, value);
    }

    private ScreenContext Context
    {
        get => field ?? throw new InvalidOperationException("The navigator has not started.");
        set;
    }

    /// <summary>Moves the work that runs on every screen, and then the current screen. A timed set saves at its target on any screen.</summary>
    public void Tick()
    {
        Context.Services.Pulse.Tick();
        Current.Tick();
    }

    /// <summary>Shows Train.</summary>
    /// <param name="context">The screen context.</param>
    /// <returns>A task that completes when Train has its data.</returns>
    public Task StartAsync(ScreenContext context)
    {
        Context = context;
        return ShowTabAsync(Tab.Train);
    }

    /// <summary>Shows a tab. The stack becomes Train, then the tab.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The tab is not a defined value.</exception>
    public Task ShowTabAsync(Tab tab)
    {
        Screen screen = tab switch
        {
            Tab.Train => new TrainViewModel(Context),
            Tab.History => new HistoryViewModel(Context),
            Tab.Settings => new SettingsViewModel(Context),
            _ => throw new ArgumentOutOfRangeException(nameof(tab), tab, message: null),
        };
        SelectedTab = tab;
        return ResetAsync(screen);
    }

    /// <summary>Shows the active workout on Train.</summary>
    /// <param name="sessionId">The open session.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowActiveAsync(Guid sessionId)
    {
        return ResetAsync(new ActiveWorkoutViewModel(Context, sessionId));
    }

    /// <summary>
    /// Shows the active workout on Train with the question to finish or to discard it. Only the confirmation ends the
    /// workout (R16). The workout records only after the user cancels the question.
    /// </summary>
    /// <param name="sessionId">The open session.</param>
    /// <param name="end">What the question ends.</param>
    /// <returns>A task that completes when the question shows.</returns>
    public async Task ShowActiveAsync(Guid sessionId, WorkoutEnd end)
    {
        ActiveWorkoutViewModel active = new(Context, sessionId);
        active.Recording.HoldUntilAnswer();
        await ResetAsync(active).ConfigureAwait(true);
        await (end == WorkoutEnd.Discard ? active.AskDiscardAsync() : active.AskFinishAsync()).ConfigureAwait(true);
    }

    /// <summary>Shows the summary of a finished workout on Train.</summary>
    /// <param name="sessionId">The finished session.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowSummaryAsync(Guid sessionId)
    {
        return ResetAsync(new WorkoutDetailViewModel(Context, sessionId, isSummary: true));
    }

    /// <summary>Shows the detail of a finished workout on the current screen.</summary>
    /// <param name="sessionId">The finished session.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowDetailAsync(Guid sessionId)
    {
        return PushAsync(new WorkoutDetailViewModel(Context, sessionId, isSummary: false));
    }

    /// <summary>Shows the page of a strength exercise on the current screen. Back returns to it.</summary>
    /// <param name="exercise">The exercise as the workout recorded it.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowExerciseAsync(ExerciseSnapshot exercise)
    {
        return PushAsync(new ExerciseViewModel(Context, exercise));
    }

    /// <summary>Shows the page of a cardio type on the current screen. Back returns to it.</summary>
    /// <param name="type">The cardio type.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowCardioAsync(CardioType type)
    {
        return PushAsync(new CardioViewModel(Context, type));
    }

    /// <summary>Shows the sets per muscle of a week on the current screen. Back returns to it.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowMuscleSetsAsync()
    {
        return PushAsync(new MuscleSetsViewModel(Context));
    }

    /// <summary>Shows the correction of a finished workout on its detail. Back returns to the detail.</summary>
    /// <param name="sessionId">The finished session.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowCorrectionAsync(Guid sessionId)
    {
        return PushAsync(new WorkoutCorrectionViewModel(Context, sessionId));
    }

    /// <summary>Shows the editor of a routine on the current screen. Back returns to it.</summary>
    /// <param name="routineId">The routine.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowRoutineEditorAsync(Guid routineId)
    {
        return PushAsync(new RoutineEditorViewModel(Context, routineId));
    }

    /// <summary>Shows the sensor screen on the current screen. Back returns to it with its state.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowSensorsAsync()
    {
        return PushAsync(new SensorsViewModel(Context));
    }

    /// <summary>Shows the heart rate zone settings on the current screen. Back returns to it.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowZonesAsync()
    {
        return PushAsync(new HeartRateZonesViewModel(Context));
    }

    /// <summary>Shows the backup screen.</summary>
    /// <returns>A task that completes when the screen shows.</returns>
    public Task ShowBackupAsync()
    {
        return PushAsync(new BackupViewModel(Context));
    }

    /// <summary>Shows Train with nothing on it.</summary>
    /// <returns>A task that completes when Train has its data.</returns>
    public Task ShowTrainAsync()
    {
        return ShowTabAsync(Tab.Train);
    }

    /// <summary>
    /// Goes back one step, as the Android back action does: it closes a question or a picker, or it shows the screen before.
    /// </summary>
    /// <returns>False when Train shows, so the app leaves. True when the navigator handled back.</returns>
    public async Task<bool> GoBackAsync()
    {
        if (Current.TryCloseOverlay())
        {
            return true;
        }

        if (_stack.Count <= 1)
        {
            return false;
        }

        _stack[^1].Deactivate();
        _stack.RemoveAt(_stack.Count - 1);
        if (_stack.Count == 1)
        {
            SelectedTab = Tab.Train;
        }

        await Current.ActivateAsync().ConfigureAwait(true);
        OnPropertyChanged(nameof(Current));
        return true;
    }

    private Task ResetAsync(Screen screen)
    {
        foreach (Screen dropped in _stack)
        {
            dropped.Deactivate();
        }

        _stack.Clear();
        if (screen is not TrainViewModel)
        {
            _stack.Add(new TrainViewModel(Context));
        }

        return PushAsync(screen);
    }

    private async Task PushAsync(Screen screen)
    {
        if (_stack.Count > 0)
        {
            _stack[^1].Cover();
        }

        _stack.Add(screen);

        // The read starts before the view exists, so the store works while the UI thread builds the view.
        Task activation = screen.ActivateAsync();
        OnPropertyChanged(nameof(Current));
        await activation.ConfigureAwait(true);
    }
}
