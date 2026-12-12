using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// The back stack of the screens (AC-058). Home is the root. Each other tab, the active workout and the summary sit
/// directly on Home, so back from them goes to Home. A detail sits on the screen that opened it. Back never ends or
/// discards a workout.
/// </summary>
internal sealed class Navigator : ObservableObject
{
    private readonly List<Screen> _stack = [];
    private bool _privacyOnly;

    /// <summary>
    /// Occurs when the user goes back from the privacy screen that Health Connect opened (issue #71). The host then
    /// closes, so Health Connect shows again.
    /// </summary>
    public event EventHandler? Left;

    /// <summary>Gets the screen that shows.</summary>
    public Screen Current => _stack[^1];

    /// <summary>
    /// Gets a value indicating whether the navigator handles back: an overlay shows, a screen is under the current one, or
    /// the privacy screen that Health Connect opened shows. Back on that screen raises <see cref="Left"/>.
    /// </summary>
    public bool CanGoBack => Current.HasOverlay || _stack.Count > 1 || _privacyOnly;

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

    /// <summary>Shows Home.</summary>
    /// <param name="context">The screen context.</param>
    /// <returns>A task that completes when Home has its data.</returns>
    public Task StartAsync(ScreenContext context)
    {
        Context = context;
        return ShowTabAsync(Tab.Home);
    }

    /// <summary>
    /// Shows only how Kynex uses Health Connect, with no screen under it. Health Connect opens it from its permission
    /// request. Back raises <see cref="Left"/>.
    /// </summary>
    /// <param name="context">The screen context.</param>
    /// <returns>A task that completes when the screen shows.</returns>
    public Task StartHealthPrivacyAsync(ScreenContext context)
    {
        Context = context;
        _privacyOnly = true;
        _stack.Clear();
        return PushAsync(new HealthPrivacyViewModel(Context));
    }

    /// <summary>Shows a tab. The stack becomes Home, then the tab.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The tab is not a defined value.</exception>
    public Task ShowTabAsync(Tab tab)
    {
        Screen screen = tab switch
        {
            Tab.Home => new HomeViewModel(Context),
            Tab.Workouts => new WorkoutsViewModel(Context),
            Tab.Progress => new ProgressViewModel(Context),
            Tab.History => new HistoryViewModel(Context),
            _ => throw new ArgumentOutOfRangeException(nameof(tab), tab, message: null),
        };
        SelectedTab = tab;
        return ResetAsync(screen);
    }

    /// <summary>Shows the active workout on Home.</summary>
    /// <param name="sessionId">The open session.</param>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowActiveAsync(Guid sessionId)
    {
        return ResetAsync(new ActiveWorkoutViewModel(Context, sessionId));
    }

    /// <summary>
    /// Shows the active workout on Home with the question to finish or to discard it. Only the confirmation ends the
    /// workout (AC-019). The workout records only after the user cancels the question.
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

    /// <summary>Shows the summary of a finished workout on Home.</summary>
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

    /// <summary>Shows how Kynex uses Health Connect on the current screen. Back returns to it.</summary>
    /// <returns>A task that completes when the screen shows.</returns>
    public Task ShowHealthPrivacyAsync()
    {
        return Current is HealthPrivacyViewModel ? Task.CompletedTask : PushAsync(new HealthPrivacyViewModel(Context));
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

    /// <summary>Opens the settings on the current screen.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowSettingsAsync()
    {
        return PushAsync(new SettingsViewModel(Context));
    }

    /// <summary>Shows the sensor screen on the current screen. Back returns to it with its state.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowSensorsAsync()
    {
        return PushAsync(new SensorsViewModel(Context));
    }

    /// <summary>Shows the update screen on the current screen (R-045). Back returns to it.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowUpdatesAsync()
    {
        return PushAsync(new UpdateViewModel(Context));
    }

    /// <summary>Shows the weekly schedule on the current screen. Back returns to it.</summary>
    /// <returns>A task that completes when the screen has its data.</returns>
    public Task ShowScheduleAsync()
    {
        return PushAsync(new ScheduleViewModel(Context));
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

    /// <summary>Shows Home with nothing on it.</summary>
    /// <returns>A task that completes when Home has its data.</returns>
    public Task ShowHomeAsync()
    {
        return ShowTabAsync(Tab.Home);
    }

    /// <summary>
    /// Goes back one step, as the Android back action does: it closes a question or a picker, or it shows the screen before.
    /// On the privacy screen that Health Connect opened, it raises <see cref="Left"/>, so the host closes.
    /// </summary>
    /// <returns>False when Home shows, so the app leaves. True when the navigator handled back.</returns>
    public async Task<bool> GoBackAsync()
    {
        if (Current.TryCloseOverlay())
        {
            return true;
        }

        if (_stack.Count <= 1)
        {
            if (!_privacyOnly)
            {
                return false;
            }

            Left?.Invoke(this, EventArgs.Empty);
            return true;
        }

        _stack.RemoveAt(_stack.Count - 1);
        if (_stack.Count == 1)
        {
            SelectedTab = Tab.Home;
        }

        await Current.ActivateAsync().ConfigureAwait(true);
        OnPropertyChanged(nameof(Current));
        return true;
    }

    private Task ResetAsync(Screen screen)
    {
        _privacyOnly = false;
        _stack.Clear();
        if (screen is not HomeViewModel)
        {
            _stack.Add(new HomeViewModel(Context));
        }

        return PushAsync(screen);
    }

    private async Task PushAsync(Screen screen)
    {
        _stack.Add(screen);
        OnPropertyChanged(nameof(Current));
        await screen.ActivateAsync().ConfigureAwait(true);
    }
}
