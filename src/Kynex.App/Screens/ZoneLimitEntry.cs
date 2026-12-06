using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>One typed zone limit, in percent of the maximum heart rate.</summary>
/// <param name="label">The label of the input, such as "Zone 2 starts at (% of maximum)".</param>
internal sealed class ZoneLimitEntry(string label) : ObservableObject
{
    /// <summary>Gets the label of the input.</summary>
    public string Label { get; } = label;

    /// <summary>Gets or sets the typed percent.</summary>
    public string Text
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;
}
