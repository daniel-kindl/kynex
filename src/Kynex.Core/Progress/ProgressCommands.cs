using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// Reads workout progress from the store and runs the explicit zone recalculation (HR-001 step 6). A read changes no
/// observation: after the read, it only saves the derived heart rate summaries that it had to calculate (#101). A
/// recalculation only adds a derived zone view: it changes no observation, no workout and no earlier view.
/// </summary>
public sealed class ProgressCommands
{
    private const string LIST_PROGRESS = "list-progress";
    private const string LIST_PERIOD = "list-progress-period";
    private const string LIST_EXERCISE = "list-progress-exercise";
    private const string FIND_PROGRESS = "find-progress";
    private const string RECALCULATE_ZONES = "recalculate-zones";
    private const string SAVE_SUMMARIES = "save-heart-rate-summaries";
    private const int NO_ZONE_VIEW = -1;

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
    public async Task<IReadOnlyList<WorkoutProgress>> ListAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        List<NewSummary> calculated = [];
        IReadOnlyList<WorkoutProgress> workouts = await _repository.ReadAsync<IReadOnlyList<WorkoutProgress>>(
            LIST_PROGRESS,
            unit => [.. unit.ListCompleted().Select(session => Read(unit, session, now, calculated))],
            cancellationToken).ConfigureAwait(false);
        await SaveAsync(calculated, cancellationToken).ConfigureAwait(false);
        return workouts;
    }

    /// <summary>Reads each completed workout that starts at or after an instant, with its heart rate, the newest start first.</summary>
    /// <param name="since">The earliest start: the start of the period that Progress shows.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The workouts.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public async Task<IReadOnlyList<WorkoutProgress>> ListAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        List<NewSummary> calculated = [];
        IReadOnlyList<WorkoutProgress> workouts = await _repository.ReadAsync<IReadOnlyList<WorkoutProgress>>(
            LIST_PERIOD,
            unit => [.. unit.ListCompletedSince(since).Select(session => Read(unit, session, now, calculated))],
            cancellationToken).ConfigureAwait(false);
        await SaveAsync(calculated, cancellationToken).ConfigureAwait(false);
        return workouts;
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
    public async Task<WorkoutProgress?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        List<NewSummary> calculated = [];
        WorkoutProgress? workout = await _repository.ReadAsync(
            FIND_PROGRESS,
            unit => unit.Find(sessionId) is { } session ? Read(unit, session, now, calculated) : null,
            cancellationToken).ConfigureAwait(false);
        await SaveAsync(calculated, cancellationToken).ConfigureAwait(false);
        return workout;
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

    /// <summary>
    /// Reads the heart rate of a workout. A completed workout uses its stored summary when the summary is for the
    /// revisions of the workout now. Else the read calculates the summary from the samples, and adds it to the summaries
    /// to save.
    /// </summary>
    /// <param name="unit">The store unit of the read.</param>
    /// <param name="session">The workout.</param>
    /// <param name="now">The end of an active period that has not ended.</param>
    /// <param name="calculated">The summaries to save after the read.</param>
    /// <returns>The workout with its heart rate and zone views.</returns>
    private static WorkoutProgress Read(IWorkoutSessionUnit unit, WorkoutSession session, DateTimeOffset now, List<NewSummary> calculated)
    {
        IReadOnlyList<SessionZoneView> views = unit.ReadZoneViews(session.Id);
        SessionZoneView? current = views.Count == 0 ? null : views[^1];
        SessionZoneView? original = views.Count > 0 && views[0].Revision == 0 ? views[0] : null;
        int zoneRevision = current?.Revision ?? NO_ZONE_VIEW;
        bool completed = session.State == WorkoutSessionState.Completed;
        HeartRateSummary? heartRate = completed ? unit.FindHeartRateSummary(session.Id, session.Revision, zoneRevision) : null;
        if (heartRate is null)
        {
            heartRate = HeartRateMetrics.Calculate(session, unit.ReadHeartRate(session.Id), current?.Zones ?? ZoneSnapshot.NotConfigured, now);
            if (completed)
            {
                calculated.Add(new NewSummary(session.Id, session.Revision, zoneRevision, heartRate));
            }
        }

        return new WorkoutProgress(session, heartRate, original, current);
    }

    /// <summary>
    /// Saves the summaries that a read calculated. A summary is derived data, so a failed save changes nothing that the
    /// read gave: the next read calculates the summary again.
    /// </summary>
    /// <param name="calculated">The summaries that the read calculated.</param>
    /// <param name="cancellationToken">Cancels the save before it starts.</param>
    /// <returns>A task that completes after the save, or after a failed save.</returns>
    private async Task SaveAsync(List<NewSummary> calculated, CancellationToken cancellationToken)
    {
        if (calculated.Count == 0)
        {
            return;
        }

        try
        {
            _ = await _repository.UpdateAsync(
                SAVE_SUMMARIES,
                unit =>
                {
                    foreach (NewSummary summary in calculated)
                    {
                        unit.SaveHeartRateSummary(summary.SessionId, summary.SessionRevision, summary.ZoneRevision, summary.HeartRate);
                    }

                    return calculated.Count;
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            // The read already has its values. The summary waits for the next read.
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller cancelled after the read. The summary waits for the next read.
        }
    }

    /// <summary>A heart rate summary that a read calculated, with the revisions that it was made for.</summary>
    /// <param name="SessionId">The workout.</param>
    /// <param name="SessionRevision">The revision of the workout.</param>
    /// <param name="ZoneRevision">The revision of the newest zone view, or -1.</param>
    /// <param name="HeartRate">The summary.</param>
    private sealed record NewSummary(Guid SessionId, long SessionRevision, int ZoneRevision, HeartRateSummary HeartRate);
}
