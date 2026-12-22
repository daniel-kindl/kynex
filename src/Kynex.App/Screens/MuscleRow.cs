namespace Kynex.App.Screens;

/// <summary>The sets of one muscle group in the shown week.</summary>
/// <param name="Name">The name of the muscle group.</param>
/// <param name="Count">The number of sets, as text.</param>
/// <param name="Sets">The number of sets, the length of the bar.</param>
/// <param name="Maximum">The most sets of a muscle group in the week, at least 1: the length of a full bar.</param>
internal sealed record MuscleRow(string Name, string Count, int Sets, int Maximum)
{
    /// <summary>Gets a value indicating whether the muscle group has a set in the week.</summary>
    public bool HasSets => Sets > 0;
}
