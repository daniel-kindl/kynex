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
    private Task _launchCheck = Task.CompletedTask;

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
        _shell = new ShellViewModel(navigator, services.Updates);
    }

    /// <summary>
    /// Occurs once after <see cref="Launch"/>, when Train has its data. The Android host then reports the app as fully
    /// drawn, so the PERF-001 cold start ends at a responsive Train.
    /// </summary>
    public event EventHandler? Ready;

    /// <summary>
    /// Shows Train at once and reads its data in the background. An unexpected failure goes to the UI thread.
    /// </summary>
    public void Launch()
    {
        Detached.Run(LaunchAsync());
    }

    /// <summary>Shows Train and reads its data.</summary>
    /// <returns>A task that completes when Train has its data.</returns>
    public Task StartAsync()
    {
        _started = true;
        return _shell.Navigator.StartAsync(_context);
    }

    /// <summary>
    /// Runs the PERF-001 navigation benchmark on the shown app: Train, History, the detail of a workout
    /// and Settings. A trial ends when the screen has its data and the UI thread finished its layout and render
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
    /// Starts <see cref="ShowFinishAsync"/> and returns at once. An unexpected failure goes to the UI thread.
    /// </summary>
    public void RequestFinish()
    {
        Detached.Run(ShowFinishAsync());
    }

    /// <summary>
    /// Shows the open workout with the question to finish it. The Finish action of the workout notification calls it,
    /// so a finish always needs a confirmation in the app (R16). With no open workout, Train shows.
    /// </summary>
    /// <returns>A task that completes when the question or Train shows.</returns>
    public async Task ShowFinishAsync()
    {
        WorkoutSession? open = null;
        try
        {
            open = await _context.Services.Sessions.FindOpenAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // Train shows the read failure.
        }

        if (open is null)
        {
            await _shell.Navigator.ShowTrainAsync().ConfigureAwait(true);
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
    /// Sets the text scale of the OS font setting. Avalonia does not apply it. The view gets the scale now,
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
    /// Handles the Android back action at once: it starts to go back and returns true, or returns false on Train with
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
    /// <returns>False on Train, so the host lets Android leave the app.</returns>
    public Task<bool> GoBackAsync()
    {
        return _shell.Navigator.GoBackAsync();
    }

    /// <summary>Gets the task of the update check at the launch, for the tests.</summary>
    /// <returns>The task, or a completed task before the launch or without an updater.</returns>
    internal Task WhenLaunchCheckedAsync()
    {
        return _launchCheck;
    }

    private async Task LaunchAsync()
    {
        await StartAsync().ConfigureAwait(true);
        Ready?.Invoke(this, EventArgs.Empty);
        await _context.Services.LoadTimerAlertAsync().ConfigureAwait(true);

        // The check starts after Train has its data, so it never slows the cold start. A failure shows nothing (R20).
        if (_context.Services.Updates is { } updater)
        {
            _launchCheck = Task.Run(() => updater.CheckAtLaunchAsync(CancellationToken.None));
            await _launchCheck.ConfigureAwait(true);
        }
    }
}
