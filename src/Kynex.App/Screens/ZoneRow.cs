using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>One zone in the zone table: its name, the field of its start, and its saved range in bpm.</summary>
/// <param name="number">The zone number, from 1.</param>
/// <param name="name">The name, such as "Zone 2".</param>
/// <param name="start">The typed start of the zone, in percent of the maximum heart rate.</param>
internal sealed class ZoneRow(int number, string name, ZoneLimitEntry start) : ObservableObject
{
    /// <summary>Gets the zone number, from 1. It selects the zone color.</summary>
    public int Number { get; } = number;

    /// <summary>Gets the name, such as "Zone 2".</summary>
    public string Name { get; } = name;

    /// <summary>Gets the typed start of the zone.</summary>
    public ZoneLimitEntry Start { get; } = start;

    /// <summary>Gets the saved range in bpm, such as "99 to 116 bpm", or an empty text when no zones are saved.</summary>
    public string Range
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasRange));
            }
        }
    } = string.Empty;

    /// <summary>Gets a value indicating whether a saved range shows.</summary>
    public bool HasRange => Range.Length > 0;
}
