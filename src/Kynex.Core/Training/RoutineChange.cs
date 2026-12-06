namespace Kynex.Core.Training;

/// <summary>The result of a change to a routine.</summary>
public enum RoutineChange
{
    /// <summary>The routine applied the change.</summary>
    Applied = 0,

    /// <summary>The routine has no activity with the given identifier. The routine did not change.</summary>
    UnknownActivity = 1,

    /// <summary>The routine already has an activity with the given identifier. The routine did not change.</summary>
    DuplicateIdentifier = 2,

    /// <summary>The measurement form of a target is not the form of its activity, or the activity is a cardio activity, which has no targets or rest. The routine did not change.</summary>
    FormMismatch = 3,

    /// <summary>The position is outside the activities of the routine. The routine did not change.</summary>
    InvalidPosition = 4,
}
