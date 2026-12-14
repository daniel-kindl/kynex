using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The sensor screen (R-014, R-015): find the standard BLE heart rate sensors nearby, select the preferred one, change
/// it during a workout, or forget it. A workout works without a sensor.
/// </summary>
internal sealed class SensorsViewModel : Screen
{
    private static readonly TimeSpan s_searchTime = TimeSpan.FromSeconds(15);

    private readonly List<HeartRateSensor> _found = [];
    private HeartRateSensor? _preferred;
    private CancellationTokenSource? _search;
    private HeartRateAvailability _availability;

    /// <summary>Initializes a new instance of the <see cref="SensorsViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public SensorsViewModel(ScreenContext context)
        : base(context)
    {
        HeartRate = HeartRatePanel.For(context);
        SearchCommand = new AsyncCommand(() => SearchCompletion = SearchAsync(), () => !IsSearching && !IsPermissionDenied);
        ForgetCommand = new AsyncCommand(ForgetAsync, () => _preferred is not null);
        AllowBluetoothCommand = new AsyncCommand(AllowBluetoothAsync, () => IsPermissionDenied);
        BackCommand = CreateBackCommand();
        PreferredName = context.Formatter.Format(TextKey.SENSOR_NONE);
    }

    /// <summary>Gets the heart rate state of the workout.</summary>
    public HeartRatePanel HeartRate { get; }

    /// <summary>Gets the sensors that the search found, in the order in which it found them.</summary>
    public ObservableCollection<SensorItem> Found { get; } = [];

    /// <summary>Gets the name of the preferred sensor, or the none text.</summary>
    public string PreferredName
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether a sensor is preferred, so Forget shows.</summary>
    public bool HasPreferred => _preferred is not null;

    /// <summary>Gets a value indicating whether the preferred sensor is not in the nearby list, so its name shows.</summary>
    public bool ShowsPreferredName => HasPreferred && !Found.Any(static item => item.IsPreferred);

    /// <summary>Gets a value indicating whether a search may start: permission is on and no search runs.</summary>
    public bool CanSearch => !IsSearching && !IsPermissionDenied;

    /// <summary>Gets a value indicating whether a search runs.</summary>
    public bool IsSearching
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasNoneFound));
                OnPropertyChanged(nameof(CanSearch));
                SearchCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether the last search found no sensor.</summary>
    public bool HasNoneFound => !IsSearching && !IsPermissionDenied && Found.Count == 0;

    /// <summary>Gets a value indicating whether the Bluetooth permission was off at the last refresh.</summary>
    public bool IsPermissionDenied => _availability == HeartRateAvailability.PermissionDenied;

    /// <summary>Gets the task of the last search. It completes when the search ends.</summary>
    public Task SearchCompletion { get; private set; } = Task.CompletedTask;

    /// <summary>Gets the command that searches again.</summary>
    public AsyncCommand SearchCommand { get; }

    /// <summary>Gets the command that forgets the preferred sensor.</summary>
    public AsyncCommand ForgetCommand { get; }

    /// <summary>Gets the command that asks for the Bluetooth permission.</summary>
    public AsyncCommand AllowBluetoothCommand { get; }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            _preferred = await Context.Services.HeartRate.FindPreferredAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }

        Refresh();
        SearchCompletion = SearchAsync();
    }

    /// <inheritdoc/>
    public override void Tick()
    {
        HeartRate.Refresh();
    }

    private async Task SearchAsync()
    {
        Refresh();
        if (IsPermissionDenied)
        {
            return;
        }

        if (_search is not null)
        {
            await _search.CancelAsync().ConfigureAwait(true);
            _search.Dispose();
        }

        CancellationTokenSource search = new(s_searchTime);
        _search = search;
        _found.Clear();
        Refresh();
        IsSearching = true;
        try
        {
            await foreach (HeartRateSensor sensor in Context.Services.HeartRate.FindAsync(search.Token).ConfigureAwait(true))
            {
                if (!_found.Exists(found => string.Equals(found.Address, sensor.Address, StringComparison.Ordinal)))
                {
                    _found.Add(sensor);
                    Refresh();
                }
            }
        }
        catch (OperationCanceledException) when (search.IsCancellationRequested)
        {
            // The search time ended, or a new search started.
        }
        finally
        {
            if (ReferenceEquals(_search, search))
            {
                IsSearching = false;
                Refresh();
            }
        }
    }

    private async Task SelectAsync(HeartRateSensor sensor)
    {
        try
        {
            await Context.Services.HeartRate.SelectAsync(sensor, ScreenContext.NoCancel).ConfigureAwait(true);
            _preferred = sensor;
            Status = null;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_SENSOR_SAVE_FAILED);
        }

        Refresh();
    }

    private async Task ForgetAsync()
    {
        try
        {
            await Context.Services.HeartRate.ForgetAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            _preferred = null;
            Status = null;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_SENSOR_SAVE_FAILED);
        }

        Refresh();
    }

    private async Task AllowBluetoothAsync()
    {
        await Context.Services.Permission.RequestAsync().ConfigureAwait(true);
        Refresh();
        if (!IsPermissionDenied)
        {
            SearchCompletion = SearchAsync();
            await SearchCompletion.ConfigureAwait(true);
        }
    }

    private void Refresh()
    {
        // One platform check for each refresh. Each binding then reads the field.
        _availability = Context.Services.HeartRate.Availability;
        PreferredName = _preferred is { } preferred ? HeartRatePanel.NameOf(Context.Formatter, preferred) : Context.Formatter.Format(TextKey.SENSOR_NONE);
        Replace(Found, _found.Select(ToItem));
        HeartRate.Refresh();
        OnPropertyChanged(nameof(IsPermissionDenied));
        OnPropertyChanged(nameof(HasNoneFound));
        OnPropertyChanged(nameof(HasPreferred));
        OnPropertyChanged(nameof(ShowsPreferredName));
        OnPropertyChanged(nameof(CanSearch));
        ForgetCommand.RaiseCanExecuteChanged();
        AllowBluetoothCommand.RaiseCanExecuteChanged();
        SearchCommand.RaiseCanExecuteChanged();
    }

    private SensorItem ToItem(HeartRateSensor sensor)
    {
        string name = HeartRatePanel.NameOf(Context.Formatter, sensor);
        return new SensorItem(
            name,
            Context.Formatter.Format(TextKey.SENSOR_USE, name),
            string.Equals(_preferred?.Address, sensor.Address, StringComparison.Ordinal),
            new AsyncCommand(() => SelectAsync(sensor)));
    }

    private static void Replace(ObservableCollection<SensorItem> target, IEnumerable<SensorItem> items)
    {
        target.Clear();
        foreach (SensorItem item in items)
        {
            target.Add(item);
        }
    }
}
