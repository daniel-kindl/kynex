using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// Reads workout progress from the store and runs the explicit zone recalculation (HR-001 step 6). A read never writes.
/// A recalculation only adds a derived zone view: it changes no observation, no workout and no earlier view.
/// </summary>
public sealed class ProgressCommands
{
    private const string LIST_PROGRESS = "list-progress";
    private const string LIST_PERIOD = "list-progress-period";
    private const string LIST_EXERCISE = "list-progress-exercise";
    private const string FIND_PROGRESS = "find-progress";
    private const string RECALCULATE_ZONES = "recalculate-zones";

    private readonly IWorkoutSessionRepository _repository;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="ProgressCommands"/> class.</summary>
    /// <param name="repository">The store.</param>
    /// <param name="timeProvider">The clock.</param>
    public ProgressCommands(IWorkoutSessionRepository repository, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _repository = repository;
        _timeProvider = timeProvider;
    }

    /// <summary>Reads each completed workout with its heart rate, the newest start first.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The workouts.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<WorkoutProgress>> ListAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        return _repository.ReadAsync<IReadOnlyList<WorkoutProgress>>(
            LIST_PROGRESS,
            unit => [.. unit.ListCompleted().Select(session => Read(unit, session, now))],
            cancellationToken);
    }

    /// <summary>Reads each completed workout that starts at or after an instant, with its heart rate, the newest start first.</summary>
    /// <param name="since">The earliest start: the start of the period that Progress shows.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The workouts.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<WorkoutProgress>> ListAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        return _repository.ReadAsync<IReadOnlyList<WorkoutProgress>>(
            LIST_PERIOD,
            unit => [.. unit.ListCompletedSince(since).Select(session => Read(unit, session, now))],
            cancellationToken);
    }

    /// <summary>
    /// Reads the personal records of an exercise from all its completed workouts (AC-008). It reads only the sets of the
    /// exercise, not each workout.
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The records, as <see cref="StrengthMetrics.Records(IEnumerable{WorkoutSession}, ExerciseKey)"/> gives them.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<StrengthRecord>> ListRecordsAsync(ExerciseSnapshot exercise, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return _repository.ReadAsync(LIST_EXERCISE, unit => StrengthMetrics.Records(unit.ListCompletedSetsOf(exercise)), cancellationToken);
    }

    /// <summary>Reads one workout with its heart rate and its zone views.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The workout, or null when the store has no such workout.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<WorkoutProgress?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        return _repository.ReadAsync(
            FIND_PROGRESS,
            unit => unit.Find(sessionId) is { } session ? Read(unit, session, now) : null,
            cancellationToken);
    }

    /// <summary>
    /// Adds a derived zone view with the current settings to a completed workout ("Recalculate using current zones"). The
    /// snapshot of the start stays, and the new view shows.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public async Task<ZoneRecalculation> RecalculateAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        try
        {
            return await _repository.UpdateAsync(RECALCULATE_ZONES, unit => Recalculate(unit, sessionId, now), cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            return ZoneRecalculation.StoreFailed;
        }
    }

    /// <summary>Freezes the current zone settings as the snapshot of a workout that starts now.</summary>
    /// <param name="unit">The store unit of the start.</param>
    /// <param name="sessionId">The new workout.</param>
    /// <param name="now">The start.</param>
    internal static void FreezeAtStart(IWorkoutSessionUnit unit, Guid sessionId, DateTimeOffset now)
    {
        unit.AddZoneView(sessionId, new SessionZoneView(0, ZoneSnapshot.Freeze(unit.FindZoneSettings() ?? ZoneSettings.Default), now));
    }

    private static ZoneRecalculation Recalculate(IWorkoutSessionUnit unit, Guid sessionId, DateTimeOffset now)
    {
        WorkoutSession? session = unit.Find(sessionId);
        if (session is null)
        {
            return ZoneRecalculation.NotFound;
        }

        if (session.State != WorkoutSessionState.Completed)
        {
            return ZoneRecalculation.InvalidState;
        }

        ZoneSnapshot zones = ZoneSnapshot.Freeze(unit.FindZoneSettings() ?? ZoneSettings.Default);
        if (!zones.IsConfigured)
        {
            return ZoneRecalculation.NotConfigured;
        }

        IReadOnlyList<SessionZoneView> views = unit.ReadZoneViews(sessionId);
        int revision = views.Count == 0 ? 1 : views[^1].Revision + 1;
        unit.AddZoneView(sessionId, new SessionZoneView(revision, zones, now));
        return ZoneRecalculation.Applied;
    }

    private static WorkoutProgress Read(IWorkoutSessionUnit unit, WorkoutSession session, DateTimeOffset now)
    {
        IReadOnlyList<SessionZoneView> views = unit.ReadZoneViews(session.Id);
        SessionZoneView? current = views.Count == 0 ? null : views[^1];
        SessionZoneView? original = views.Count > 0 && views[0].Revision == 0 ? views[0] : null;
        HeartRateSummary heartRate = HeartRateMetrics.Calculate(session, unit.ReadHeartRate(session.Id), current?.Zones ?? ZoneSnapshot.NotConfigured, now);
        return new WorkoutProgress(session, heartRate, original, current);
    }
}
