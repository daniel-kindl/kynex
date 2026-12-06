using System;

namespace Kynex.Core.Training;

/// <summary>The results that the session commands and the correction commands share.</summary>
internal static class SessionResults
{
    /// <summary>Gets the result for a session that the store does not have.</summary>
    public static SessionCommandResult NotFound { get; } = new(SessionCommandOutcome.NotFound, Session: null);

    /// <summary>Runs a command on a stored session.</summary>
    /// <param name="unit">The store transaction.</param>
    /// <param name="sessionId">The session.</param>
    /// <param name="work">The command on the session.</param>
    /// <returns>The result of the command, or <see cref="NotFound"/> when the store has no such session.</returns>
    public static SessionCommandResult OnSession(IWorkoutSessionUnit unit, Guid sessionId, Func<WorkoutSession, SessionCommandResult> work)
    {
        return unit.Find(sessionId) is { } session ? work(session) : NotFound;
    }

    /// <summary>Runs a command that adds an activity of a catalog exercise to a stored session.</summary>
    /// <param name="unit">The store transaction.</param>
    /// <param name="sessionId">The session.</param>
    /// <param name="exerciseId">The identifier of a built-in or custom exercise.</param>
    /// <param name="add">The command on the session with the exercise.</param>
    /// <returns>
    /// The result of the command, <see cref="NotFound"/>, <see cref="SessionCommandOutcome.UnknownExercise"/> or
    /// <see cref="SessionCommandOutcome.ArchivedExercise"/>.
    /// </returns>
    public static SessionCommandResult OnExercise(IWorkoutSessionUnit unit, Guid sessionId, Guid exerciseId, Func<WorkoutSession, ExerciseDefinition, SessionCommandResult> add)
    {
        return OnSession(unit, sessionId, session => (BuiltInExercises.Find(exerciseId) ?? unit.FindCustomExercise(exerciseId)) switch
        {
            null => new SessionCommandResult(SessionCommandOutcome.UnknownExercise, session),
            { IsArchived: true } => new SessionCommandResult(SessionCommandOutcome.ArchivedExercise, session),
            { } exercise => add(session, exercise),
        });
    }

    /// <summary>Saves a session after an applied change and gives the result.</summary>
    /// <param name="unit">The store transaction.</param>
    /// <param name="session">The session.</param>
    /// <param name="change">The result of the change.</param>
    /// <returns>The result of the command.</returns>
    public static SessionCommandResult Save(IWorkoutSessionUnit unit, WorkoutSession session, SessionChange change)
    {
        if (change == SessionChange.Applied)
        {
            unit.Save(session);
        }

        return new SessionCommandResult(ToOutcome(change), session);
    }

    /// <summary>Maps the result of a session change to the outcome of a command.</summary>
    /// <param name="change">The result of the change.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The result is not defined.</exception>
    public static SessionCommandOutcome ToOutcome(SessionChange change)
    {
        return change switch
        {
            SessionChange.Applied => SessionCommandOutcome.Applied,
            SessionChange.InvalidState => SessionCommandOutcome.InvalidState,
            SessionChange.UnknownActivity => SessionCommandOutcome.UnknownActivity,
            SessionChange.DuplicateIdentifier => SessionCommandOutcome.DuplicateIdentifier,
            SessionChange.FormMismatch => SessionCommandOutcome.FormMismatch,
            SessionChange.InvalidPosition => SessionCommandOutcome.InvalidPosition,
            SessionChange.UnknownSet => SessionCommandOutcome.UnknownSet,
            SessionChange.InvalidActivityState => SessionCommandOutcome.InvalidActivityState,
            SessionChange.NoRest => SessionCommandOutcome.NoRest,
            SessionChange.InvalidTime => SessionCommandOutcome.InvalidTime,
            SessionChange.NotesTooLong => SessionCommandOutcome.NotesTooLong,
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, message: null),
        };
    }
}
