using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Screens;
using Kynex.App.Text;
using Kynex.App.Views;
using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.App;

/// <summary>
/// The workout app: its screens, its navigation and its view. The Android host creates one instance, calls
/// <see cref="Launch"/>, shows <see cref="CreateView"/> and sends the Android back action to <see cref="HandleBack"/>.
/// </summary>
public sealed class WorkoutApp
{
    private readonly ShellViewModel _shell;
    private readonly ScreenContext _context;
    private Func<double, double> _textScale = static size => size;
    private Control? _view;
    private static readonly TimeSpan s_trialTimeout = TimeSpan.FromSeconds(5);
    private bool _started;

    /// <summary>Initializes a new instance of the <see cref="WorkoutApp"/> class. The app uses the current culture, and it asks the clock for the time zone at each use.</summary>
    /// <param name="services">The commands on the store.</param>
    public WorkoutApp(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        Navigator navigator = new();
        _context = new ScreenContext(
            services,
            navigator,
            new ValueFormatter(new ResourceTextSource(), CultureInfo.CurrentCulture));
        _shell = new ShellViewModel(navigator);
        navigator.Left += OnLeft;
        services.Backup?.Commands.Restored += OnRestored;
    }

    /// <summary>
    /// Occurs when the user goes back from the privacy screen that <see cref="LaunchHealthPrivacy"/> shows. The host
    /// then closes, so Health Connect shows again (issue #71).
    /// </summary>
    public event EventHandler? Left;

    /// <summary>
    /// Occurs once after <see cref="Launch"/>, when Home has its data. The Android host then reports the app as fully
    /// drawn, so the PERF-001 cold start ends at a responsive Home (AC-039).
    /// </summary>
    public event EventHandler? Ready;

    /// <summary>
    /// Shows Home at once and reads its data in the background. An unexpected failure goes to the UI thread.
    /// </summary>
    public void Launch()
    {
        Detached.Run(LaunchAsync());
    }

    /// <summary>Shows Home and reads its data.</summary>
    /// <returns>A task that completes when Home has its data.</returns>
    public Task StartAsync()
    {
        _started = true;
        return _shell.Navigator.StartAsync(_context);
    }

    /// <summary>
    /// Runs the PERF-001 navigation benchmark (AC-039) on the shown app: Home, History, the detail of a workout,
    /// Progress and Workouts. A trial ends when the screen has its data and the UI thread finished its layout and render
    /// work. Only the smoke build of the Android host calls it.
    /// </summary>
    /// <param name="detailSessionId">A finished workout to open in the detail.</param>
    /// <param name="rounds">The number of rounds. Each round times each transition once.</param>
    /// <param name="cancellationToken">Stops the benchmark between two trials.</param>
    /// <returns>Each trial, in the order of the run.</returns>
    public Task<IReadOnlyList<NavigationTrial>> MeasureNavigationAsync(Guid detailSessionId, int rounds, CancellationToken cancellationToken)
    {
        return NavigationBenchmark.RunAsync(
            _shell.Navigator,
            detailSessionId,
            rounds,
            static () => Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background).GetTask(),
            s_trialTimeout,
            cancellationToken);
    }

    /// <summary>
    /// Starts <see cref="StartHealthPrivacyAsync"/> and returns at once. Health Connect opens the app this way from its
    /// permission request.
    /// </summary>
    public void LaunchHealthPrivacy()
    {
        Detached.Run(StartHealthPrivacyAsync());
    }

    /// <summary>Shows only how Kynex uses Health Connect. Back raises <see cref="Left"/> in place of showing Home.</summary>
    /// <returns>A task that completes when the screen shows.</returns>
    public Task StartHealthPrivacyAsync()
    {
        _started = true;
        return _shell.Navigator.StartHealthPrivacyAsync(_context);
    }

    private void OnLeft(object? sender, EventArgs e)
    {
        Left?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// After a restore, asks for a Health Connect sync of the restored workouts and checks the reminders of the restored
    /// schedule. Both run in the background.
    /// </summary>
    /// <param name="sender">The backup commands.</param>
    /// <param name="e">No data.</param>
    private void OnRestored(object? sender, EventArgs e)
    {
        _context.Services.HealthConnect?.Sync.RequestSync();
        Detached.Run(_context.Services.Reminders.CheckAsync(ReminderTrigger.Edited, ScreenContext.NoCancel));
    }

    /// <summary>
    /// Checks the reminders and sets the alarm for the next one, as the app does when it starts or comes to the front.
    /// It returns at once. A failure goes to the log of the reminders.
    /// </summary>
    public void CheckReminders()
    {
        Detached.Run(_context.Services.Reminders.CheckAsync(ReminderTrigger.Launch, ScreenContext.NoCancel));
    }

    /// <summary>
    /// Starts <see cref="ShowFinishAsync"/> and returns at once. An unexpected failure goes to the UI thread.
    /// </summary>
    public void RequestFinish()
    {
        Detached.Run(ShowFinishAsync());
    }

    /// <summary>
    /// Shows the open workout with the question to finish it. The Finish action of the workout notification calls it,
    /// so a finish always needs a confirmation in the app (AC-019). With no open workout, Home shows.
    /// </summary>
    /// <returns>A task that completes when the question or Home shows.</returns>
    public async Task ShowFinishAsync()
    {
        WorkoutSession? open = null;
        try
        {
            open = await _context.Services.Sessions.FindOpenAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // Home shows the read failure.
        }

        if (open is null)
        {
            await _shell.Navigator.ShowHomeAsync().ConfigureAwait(true);
        }
        else if (_shell.Navigator.Current is ActiveWorkoutViewModel active && active.SessionId == open.Id)
        {
            // Ask on the workout that shows, so a value that the user typed stays.
            await active.AskFinishAsync().ConfigureAwait(true);
        }
        else
        {
            await _shell.Navigator.ShowActiveAsync(open.Id, WorkoutEnd.Finish).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Starts <see cref="ShowUpdatesAsync"/> and returns at once. An unexpected failure goes to the UI thread.
    /// </summary>
    public void RequestUpdates()
    {
        Detached.Run(ShowUpdatesAsync());
    }

    /// <summary>
    /// Shows the update screen. The update notification calls it. The screen shows once, also after a second tap. With
    /// no updater, the current screen stays.
    /// </summary>
    /// <returns>A task that completes when the screen shows.</returns>
    public Task ShowUpdatesAsync()
    {
        return _context.Services.Updates is null || _shell.Navigator.Current is UpdateViewModel
            ? Task.CompletedTask
            : _shell.Navigator.ShowUpdatesAsync();
    }

    /// <summary>
    /// Starts <see cref="ShowHealthPrivacyAsync"/> and returns at once. Health Connect opens the app this way from its
    /// permission screen. An unexpected failure goes to the UI thread.
    /// </summary>
    public void RequestHealthPrivacy()
    {
        Detached.Run(ShowHealthPrivacyAsync());
    }

    /// <summary>Shows how Kynex uses Health Connect. Back returns to the screen before.</summary>
    /// <returns>A task that completes when the screen shows.</returns>
    public Task ShowHealthPrivacyAsync()
    {
        return _shell.Navigator.ShowHealthPrivacyAsync();
    }

    /// <summary>Creates the view of the app.</summary>
    /// <returns>The view.</returns>
    /// <exception cref="InvalidOperationException">The app has not started, so it has no screen to show.</exception>
    public Control CreateView()
    {
        if (!_started)
        {
            throw new InvalidOperationException("Start the app before it creates its view.");
        }

        ShellView view = new() { DataContext = _shell };
        (_context.Services.Backup?.Files as StorageBackupFiles)?.Attach(view);
        Theme.TextScale.Apply(view, _textScale);
        _view = view;
        return view;
    }

    /// <summary>
    /// Creates the view that shows when the store does not open, for example after a failed update or a downgrade. It
    /// tells why, and offers to save the recovery copy and to try again.
    /// </summary>
    /// <param name="recovery">What to show and offer.</param>
    /// <returns>The view.</returns>
    public static Control CreateStoreErrorView(StoreRecovery recovery)
    {
        StorageBackupFiles files = new();
        StoreErrorView view = new() { DataContext = new StoreRecoveryViewModel(recovery, files) };
        files.Attach(view);
        return view;
    }

    /// <summary>
    /// Sets the text scale of the OS font setting (AC-060). Avalonia does not apply it. The view gets the scale now,
    /// and a view that is created later gets it too.
    /// </summary>
    /// <param name="scale">Converts a base font size in dp to the size for the OS font setting.</param>
    public void SetTextScale(Func<double, double> scale)
    {
        ArgumentNullException.ThrowIfNull(scale);
        _textScale = scale;
        if (_view is not null)
        {
            Theme.TextScale.Apply(_view, scale);
        }
    }

    /// <summary>
    /// Handles the Android back action at once: it starts to go back and returns true, or returns false on Home with
    /// nothing open, so that Android leaves the app. Back never ends or discards a workout.
    /// </summary>
    /// <returns>True when the app handles back.</returns>
    public bool HandleBack()
    {
        if (!_shell.Navigator.CanGoBack)
        {
            return false;
        }

        Detached.Run(GoBackAsync());
        return true;
    }

    /// <summary>Goes back one step. Back never ends or discards a workout.</summary>
    /// <returns>False on Home, so the host lets Android leave the app.</returns>
    public Task<bool> GoBackAsync()
    {
        return _shell.Navigator.GoBackAsync();
    }

    private async Task LaunchAsync()
    {
        await StartAsync().ConfigureAwait(true);
        Ready?.Invoke(this, EventArgs.Empty);
    }
}
