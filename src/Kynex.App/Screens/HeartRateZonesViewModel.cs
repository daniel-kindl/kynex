using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The heart rate zone settings (HR-001 step 6): the age, the maximum heart rate and the six zone limits. No age and no
/// maximum is the not configured state. A saved change applies only to workouts that start after it. Each earlier
/// workout keeps its zones.
/// </summary>
internal sealed class HeartRateZonesViewModel : Screen
{
    /// <summary>Initializes a new instance of the <see cref="HeartRateZonesViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HeartRateZonesViewModel(ScreenContext context)
        : base(context)
    {
        for (int index = 0; index < ZoneSettings.ZoneCount; index++)
        {
            Limits.Add(new ZoneLimitEntry(context.Formatter.Format(TextKey.ZONE_LIMIT_START, context.Formatter.Count(index + 1))));
        }

        Limits.Add(new ZoneLimitEntry(context.Formatter.Format(TextKey.ZONE_LIMIT_TOP, context.Formatter.Count(ZoneSettings.ZoneCount))));
        for (int index = 0; index < ZoneSettings.ZoneCount; index++)
        {
            Rows.Add(new ZoneRow(index + 1, context.Formatter.Format(TextKey.ZONE_NAME, context.Formatter.Count(index + 1)), Limits[index]));
        }

        SaveCommand = new AsyncCommand(SaveAsync);
        DefaultsCommand = new AsyncCommand(UseDefaultsAsync);
        BackCommand = CreateBackCommand();
        StateText = context.Formatter.Format(TextKey.ZONES_NOT_CONFIGURED);
    }

    /// <summary>Gets or sets the typed age in years. An empty text means no age.</summary>
    public string AgeText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed maximum heart rate in bpm. An empty text means no entered maximum.</summary>
    public string MaximumText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the six zone limits: the start of each zone, then the end of the top zone.</summary>
    public ObservableCollection<ZoneLimitEntry> Limits { get; } = [];

    /// <summary>
    /// Gets the rows of the zone table: each zone with the field of its start and its saved range. The end of the top
    /// zone has no row: it stays in <see cref="Limits"/>, so a save keeps it.
    /// </summary>
    public ObservableCollection<ZoneRow> Rows { get; } = [];

    /// <summary>Gets the saved state: not configured, or the maximum heart rate and its source.</summary>
    public string StateText
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets each saved zone in bpm. The list is empty in the not configured state.</summary>
    public ObservableCollection<DetailLine> Zones { get; } = [];

    /// <summary>Gets a value indicating whether the saved zones show.</summary>
    public bool HasZones
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command that saves the typed values.</summary>
    public AsyncCommand SaveCommand { get; }

    /// <summary>Gets the command that puts the default limits in the inputs. It saves nothing.</summary>
    public AsyncCommand DefaultsCommand { get; }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        ZoneSettings settings;
        try
        {
            settings = await Context.Services.Settings.GetZoneSettingsAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            IsSaved = false;
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        AgeText = settings.Age is { } age ? Context.Formatter.Count(age) : string.Empty;
        MaximumText = settings.MaximumBpm is { } maximum ? Context.Formatter.Count(maximum) : string.Empty;
        FillLimits(settings.Percents);
        ShowSaved(settings);
    }

    private static bool TryReadOptional(ValueFormatter formatter, string typed, out int? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(typed))
        {
            return true;
        }

        if (!formatter.TryParseCount(typed, out int number))
        {
            return false;
        }

        value = number;
        return true;
    }

    private void FillLimits(IReadOnlyList<int> percents)
    {
        for (int index = 0; index < Limits.Count; index++)
        {
            Limits[index].Text = Context.Formatter.Count(percents[index]);
        }
    }

    private void ShowSaved(ZoneSettings settings)
    {
        ZoneSnapshot zones = ZoneSnapshot.Freeze(settings);
        StateText = zones.Source switch
        {
            MaximumSource.Entered => Context.Formatter.Format(TextKey.ZONES_ENTERED, Context.Formatter.Count(zones.MaximumBpm!.Value)),
            MaximumSource.AgeEstimate => Context.Formatter.Format(TextKey.ZONES_ESTIMATED, Context.Formatter.Count(zones.MaximumBpm!.Value)),
            MaximumSource.None => Context.Formatter.Format(TextKey.ZONES_NOT_CONFIGURED),
            _ => Context.Formatter.Format(TextKey.ZONES_NOT_CONFIGURED),
        };
        Zones.Clear();
        IReadOnlyList<int> boundaries = zones.Boundaries;
        for (int index = 0; index + 1 < boundaries.Count; index++)
        {
            int top = index + 2 == boundaries.Count ? boundaries[index + 1] : boundaries[index + 1] - 1;
            Zones.Add(new DetailLine(
                Context.Formatter.Format(TextKey.ZONE_NAME, Context.Formatter.Count(index + 1)),
                Context.Formatter.Format(TextKey.HEART_RATE_RANGE, Context.Formatter.Count(boundaries[index]), Context.Formatter.Count(top))));
        }

        for (int index = 0; index < Rows.Count; index++)
        {
            Rows[index].Range = index < Zones.Count ? Zones[index].Value : string.Empty;
        }

        HasZones = Zones.Count > 0;
    }

    private bool TryRead([NotNullWhen(true)] out ZoneSettings? settings)
    {
        settings = null;
        if (!TryReadOptional(Context.Formatter, AgeText, out int? age) || !TryReadOptional(Context.Formatter, MaximumText, out int? maximum))
        {
            return false;
        }

        List<int> percents = [];
        foreach (ZoneLimitEntry limit in Limits)
        {
            if (!Context.Formatter.TryParseCount(limit.Text, out int percent))
            {
                return false;
            }

            percents.Add(percent);
        }

        return ZoneSettings.TryCreate(age, maximum, percents, out settings);
    }

    /// <summary>
    /// Gets a value indicating whether the status says that the zones were saved. The view then shows it as a success
    /// line, not as a problem.
    /// </summary>
    public bool IsSaved
    {
        get;
        private set => SetProperty(ref field, value);
    }

    private async Task SaveAsync()
    {
        if (!TryRead(out ZoneSettings? settings))
        {
            IsSaved = false;
            Status = Context.Formatter.Format(TextKey.STATUS_INVALID_ZONES);
            return;
        }

        try
        {
            await Context.Services.Settings.SetZoneSettingsAsync(settings, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            IsSaved = false;
            Status = Context.Formatter.Format(TextKey.STATUS_SAVE_FAILED);
            return;
        }

        ShowSaved(settings);
        IsSaved = true;
        Status = Context.Formatter.Format(TextKey.STATUS_ZONES_SAVED);
    }

    private Task UseDefaultsAsync()
    {
        FillLimits(ZoneSettings.DefaultPercents);
        IsSaved = false;
        Status = null;
        return Task.CompletedTask;
    }
}
