using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The muscle groups of Progress (STR-001, R-025): the share of each muscle group in the volume of the period, and the
/// volume trend of one selected muscle group.
/// </summary>
/// <param name="context">The screen context.</param>
/// <param name="select">Runs a selection and refreshes the screen.</param>
internal sealed class MuscleProgress(ScreenContext context, Func<Action, Task> select)
{
    private MuscleGroup? _selected;

    /// <summary>Gets the volume share of each muscle group in the period.</summary>
    public ObservableCollection<DetailLine> Lines { get; } = [];

    /// <summary>Gets the muscle groups with volume in the period, the largest share first.</summary>
    public ObservableCollection<ProgressChoice> Groups { get; } = [];

    /// <summary>Gets the volume trend of the selected muscle group.</summary>
    public ProgressChart Chart { get; } = new(context.Formatter);

    /// <summary>Shows the shares and the trend of the period.</summary>
    /// <param name="sessions">The completed workouts of the period, the oldest first.</param>
    /// <param name="volume">The volume of the period.</param>
    /// <param name="unit">The display unit.</param>
    public void Show(IReadOnlyList<WorkoutSession> sessions, StrengthVolume volume, WeightUnit unit)
    {
        Lines.Clear();
        foreach (DetailLine line in StrengthProgress.Muscles(context, volume, unit))
        {
            Lines.Add(line);
        }

        IReadOnlyList<MuscleGroup> groups = StrengthProgress.MuscleGroups(volume);
        if (_selected is not { } current || !groups.Contains(current))
        {
            _selected = groups.Count > 0 ? groups[0] : null;
        }

        Groups.Clear();
        foreach (MuscleGroup group in groups)
        {
            Groups.Add(new ProgressChoice(nameof(Groups), context.Formatter.Format(TextKey.Muscle(group)), () => select(() => _selected = group)) { IsSelected = group == _selected });
        }

        if (_selected is { } selected)
        {
            StrengthProgress.ShowMuscleTrend(context, Chart, sessions, selected, unit);
        }
        else
        {
            Chart.Show(string.Empty, [], context.Formatter.Number);
        }
    }
}
