namespace Kynex.Core.Training;

/// <summary>
/// The fields of the current entry that the user changed from the offered values, and their new values. A field that the
/// user did not change, or that is unreadable while the user types, is not edited, and it is no reference (R5).
/// </summary>
/// <param name="WeightEdited">True when the weight is changed and readable.</param>
/// <param name="Weight">The new weight. Null with <paramref name="WeightEdited"/> means no weight, such as no added load.</param>
/// <param name="RepsEdited">True when the repetitions are changed and readable.</param>
/// <param name="Repetitions">The new repetitions.</param>
/// <param name="DurationEdited">True when the duration is changed and readable.</param>
/// <param name="Duration">The new duration.</param>
public sealed record SetEdits(bool WeightEdited, Weight? Weight, bool RepsEdited, Repetitions? Repetitions, bool DurationEdited, Duration? Duration)
{
    /// <summary>Gets edits with no field changed.</summary>
    public static SetEdits None { get; } = new(WeightEdited: false, Weight: null, RepsEdited: false, Repetitions: null, DurationEdited: false, Duration: null);
}
