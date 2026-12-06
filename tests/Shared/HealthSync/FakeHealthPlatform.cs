using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;

namespace Kynex.Tests;

/// <summary>
/// An in-memory Health Connect. It keeps one Kynex record per client record ID and replaces a record only for a higher
/// version, as Health Connect does. It keeps the exercise sessions of other apps and a change log of the exercise
/// sessions of each app, Kynex too. It checks the permission of each call. A test can make the next calls fail or wait.
/// </summary>
internal sealed class FakeHealthPlatform : IHealthRecordSync
{
    public const string KYNEX = "app.kynex";

    private readonly Dictionary<OwnedRecordKey, OwnedHealthRecord> _owned = [];
    private readonly Dictionary<string, ExternalExerciseSession> _sessions = [with(StringComparer.Ordinal)];
    private readonly List<(ExternalExerciseSession? Upserted, string? Deleted)> _changes = [];

    public string OwnPackage => KYNEX;

    public bool IsAvailable { get; set; } = true;

    public HealthPermissions Granted { get; set; } = HealthPermissions.All;

    /// <summary>Gets the Kynex records in this Health Connect.</summary>
    public IReadOnlyDictionary<OwnedRecordKey, OwnedHealthRecord> Owned => _owned;

    /// <summary>Gets the number of records that this Health Connect stored or replaced.</summary>
    public int Writes { get; private set; }

    /// <summary>Gets the number of write and delete calls.</summary>
    public int WriteCalls { get; private set; }

    /// <summary>Gets each call, as text, in order.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Gets the failures of the next writes. A write takes one.</summary>
    public Queue<HealthFailure> UpsertFailures { get; } = new();

    /// <summary>Gets the failures of the next deletes. A delete takes one.</summary>
    public Queue<HealthFailure> DeleteFailures { get; } = new();

    /// <summary>Gets the failures of the next reads: a token, a change page or a session page. A read takes one.</summary>
    public Queue<HealthFailure> ReadFailures { get; } = new();

    /// <summary>Gets the change tokens that Health Connect no longer knows.</summary>
    public HashSet<string> ExpiredTokens { get; } = [with(StringComparer.Ordinal)];

    /// <summary>Gets or sets the number of changes or sessions in one page.</summary>
    public int PageSize { get; set; } = 100;

    /// <summary>Gets or sets a gate. While it is set, each call waits for it.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Gets or sets an exception that the access check throws, as a broken platform does.</summary>
    public Exception? Fault { get; set; }

    /// <summary>Gets the number of access checks.</summary>
    public int AccessChecks { get; private set; }

    /// <summary>Gets the number of reads.</summary>
    public int Reads { get; private set; }

    /// <summary>Gets the change token of the next change.</summary>
    public string CurrentToken => Token(_changes.Count);

    public static ExternalExerciseSession Session(string package, string recordId, DateTimeOffset start, TimeSpan length)
    {
        return new ExternalExerciseSession(
            package,
            recordId,
            ClientRecordId: null,
            package + " label",
            new HealthInterval(start, start + length),
            start.Offset,
            HealthExerciseType.Running,
            start + length);
    }

    /// <summary>Writes or replaces an exercise session of another app, as that app does.</summary>
    /// <param name="session">The session.</param>
    public void Write(ExternalExerciseSession session)
    {
        _sessions[session.RecordId] = session;
        _changes.Add((session, null));
    }

    /// <summary>Deletes an exercise session of another app, as that app does.</summary>
    /// <param name="recordId">The record ID.</param>
    public void Remove(string recordId)
    {
        _ = _sessions.Remove(recordId);
        _changes.Add((null, recordId));
    }

    public async Task<HealthAccess> GetAccessAsync(CancellationToken cancellationToken)
    {
        AccessChecks++;
        await WaitAsync(cancellationToken).ConfigureAwait(false);
        return Fault is { } fault
            ? throw fault
            : new HealthAccess(IsAvailable, IsAvailable ? Granted : HealthPermissions.None);
    }

    public async Task<HealthFailure> UpsertAsync(IReadOnlyList<OwnedHealthRecord> records, CancellationToken cancellationToken)
    {
        await WaitAsync(cancellationToken).ConfigureAwait(false);
        WriteCalls++;
        Calls.Add("upsert " + string.Join(' ', records.Select(static record => record.Key.ClientRecordId + "@" + record.Version.ToString(CultureInfo.InvariantCulture))));
        HealthFailure failure = Check(HealthPermissions.Export, UpsertFailures);
        if (failure != HealthFailure.None)
        {
            return failure;
        }

        foreach (OwnedHealthRecord record in records)
        {
            if (!_owned.TryGetValue(record.Key, out OwnedHealthRecord? stored) || record.Version > stored.Version)
            {
                _owned[record.Key] = record;
                Writes++;
                if (record is ExerciseSessionExport session)
                {
                    Write(new ExternalExerciseSession(KYNEX, "hc-" + session.Key.ClientRecordId, session.Key.ClientRecordId, "Kynex", new HealthInterval(session.Start, session.End), session.UtcOffset, session.ExerciseType, session.End));
                }
            }
        }

        return HealthFailure.None;
    }

    public async Task<HealthFailure> DeleteAsync(IReadOnlyList<OwnedRecordKey> keys, CancellationToken cancellationToken)
    {
        await WaitAsync(cancellationToken).ConfigureAwait(false);
        WriteCalls++;
        Calls.Add("delete " + string.Join(' ', keys.Select(static key => key.ClientRecordId)));
        HealthFailure failure = Check(HealthPermissions.Export, DeleteFailures);
        if (failure != HealthFailure.None)
        {
            return failure;
        }

        foreach (OwnedRecordKey key in keys)
        {
            if (_owned.Remove(key) && key.Kind == HealthRecordKind.ExerciseSession)
            {
                Remove("hc-" + key.ClientRecordId);
            }
        }

        return HealthFailure.None;
    }

    public async Task<HealthChangeToken> GetChangeTokenAsync(CancellationToken cancellationToken)
    {
        await WaitAsync(cancellationToken).ConfigureAwait(false);
        Calls.Add("token");
        HealthFailure failure = Read();
        return failure == HealthFailure.None ? new HealthChangeToken(failure, CurrentToken) : new HealthChangeToken(failure, Token: null);
    }

    public async Task<HealthChangesPage> ReadChangesAsync(string token, CancellationToken cancellationToken)
    {
        await WaitAsync(cancellationToken).ConfigureAwait(false);
        Calls.Add("changes " + token);
        HealthFailure failure = ExpiredTokens.Contains(token) ? HealthFailure.TokenExpired : Read();
        if (failure != HealthFailure.None)
        {
            return HealthChangesPage.Failed(failure);
        }

        int from = int.Parse(token.AsSpan(1), CultureInfo.InvariantCulture);
        (ExternalExerciseSession? Upserted, string? Deleted)[] page = [.. _changes.Skip(from).Take(PageSize)];
        int next = from + page.Length;
        return new HealthChangesPage(
            HealthFailure.None,
            [.. page.Where(static change => change.Upserted is not null).Select(static change => change.Upserted!)],
            [.. page.Where(static change => change.Deleted is not null).Select(static change => change.Deleted!)],
            Token(next),
            next < _changes.Count);
    }

    public async Task<HealthSessionsPage> ReadSessionsAsync(DateTimeOffset from, string? pageToken, CancellationToken cancellationToken)
    {
        await WaitAsync(cancellationToken).ConfigureAwait(false);
        Calls.Add("sessions " + (pageToken ?? "first"));
        HealthFailure failure = Read();
        if (failure != HealthFailure.None)
        {
            return HealthSessionsPage.Failed(failure);
        }

        int skip = pageToken is null ? 0 : int.Parse(pageToken, CultureInfo.InvariantCulture);
        ExternalExerciseSession[] all = [.. _sessions.Values.Where(session => session.Time.End > from).OrderBy(static session => session.RecordId, StringComparer.Ordinal)];
        int next = skip + PageSize;
        return new HealthSessionsPage(HealthFailure.None, [.. all.Skip(skip).Take(PageSize)], next < all.Length ? next.ToString(CultureInfo.InvariantCulture) : null);
    }

    /// <summary>Gets the client record IDs of the Kynex records, in order.</summary>
    /// <returns>The IDs.</returns>
    public string[] OwnedIds()
    {
        return [.. _owned.Keys.Select(static key => key.ClientRecordId).Order(StringComparer.Ordinal)];
    }

    private static string Token(int index)
    {
        return "t" + index.ToString(CultureInfo.InvariantCulture);
    }

    private HealthFailure Read()
    {
        Reads++;
        return Check(HealthPermissions.ExerciseRead, ReadFailures);
    }

    private HealthFailure Check(HealthPermissions needed, Queue<HealthFailure> failures)
    {
        return (IsAvailable, Granted.HasFlag(needed), failures.Count > 0) switch
        {
            (false, _, _) => HealthFailure.Unavailable,
            (true, false, _) => HealthFailure.PermissionDenied,
            (true, true, true) => failures.Dequeue(),
            _ => HealthFailure.None,
        };
    }

    private Task WaitAsync(CancellationToken cancellationToken)
    {
        return Gate is { } gate ? gate.Task.WaitAsync(cancellationToken) : Task.CompletedTask;
    }
}
