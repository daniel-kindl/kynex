using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;

namespace Kynex.Tests;

/// <summary>
/// An in-memory Health Connect. It keeps one record per client record ID and replaces a record only for a higher
/// version, as Health Connect does. It checks the permission of each call. A test can make the next calls fail or wait.
/// </summary>
internal sealed class FakeHealthPlatform : IHealthRecordSync
{
    private readonly Dictionary<OwnedRecordKey, OwnedHealthRecord> _owned = [];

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

    /// <summary>Gets or sets a gate. While it is set, each call waits for it.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Gets or sets an exception that the access check throws, as a broken platform does.</summary>
    public Exception? Fault { get; set; }

    /// <summary>Gets the number of access checks.</summary>
    public int AccessChecks { get; private set; }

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
            _ = _owned.Remove(key);
        }

        return HealthFailure.None;
    }

    /// <summary>Gets the client record IDs of the Kynex records, in order.</summary>
    /// <returns>The IDs.</returns>
    public string[] OwnedIds()
    {
        return [.. _owned.Keys.Select(static key => key.ClientRecordId).Order(StringComparer.Ordinal)];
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
