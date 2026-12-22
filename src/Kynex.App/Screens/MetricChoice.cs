using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.Core.Progress;

namespace Kynex.App.Screens;

/// <summary>A metric that the exercise page can show. One is selected at a time.</summary>
/// <param name="metric">The metric.</param>
/// <param name="name">The shown name.</param>
/// <param name="select">Selects the metric on the page.</param>
internal sealed class MetricChoice(ExerciseMetric metric, string name, Action<ExerciseMetric> select) : ObservableObject
{
    /// <summary>Gets the shown name.</summary>
    public string Name { get; } = name;

    /// <summary>Gets a value indicating whether the page shows the metric.</summary>
    public bool IsSelected { get; private set; }

    /// <summary>Gets the command that shows the metric.</summary>
    public AsyncCommand SelectCommand { get; } = new(() =>
    {
        select(metric);
        return Task.CompletedTask;
    });

    /// <summary>Tells the choice which metric the page shows.</summary>
    /// <param name="shown">The metric that the page shows.</param>
    public void Update(ExerciseMetric shown)
    {
        IsSelected = metric == shown;

        // A tap on the chosen button toggles it on screen, so the property says its state again, also when it is the same.
        OnPropertyChanged(nameof(IsSelected));
    }
}
