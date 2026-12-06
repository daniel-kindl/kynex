using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Lets the operations on one database file run at the same time, and lets a restore run alone. Each store that opens the
/// same file shares one gate, so no write comes between the copy of a restore and the check before it.
/// </summary>
internal sealed class StoreGate
{
    private static readonly ConcurrentDictionary<string, StoreGate> Gates = new(StringComparer.Ordinal);

    private readonly object _sync = new();
    private int _operations;
    private bool _exclusive;

    /// <summary>Gives the gate of a database file.</summary>
    /// <param name="databasePath">The path of the file.</param>
    /// <returns>The gate.</returns>
    public static StoreGate For(string databasePath)
    {
        return Gates.GetOrAdd(Path.GetFullPath(databasePath), static _ => new StoreGate());
    }

    /// <summary>Waits until no exclusive operation runs, and then starts an operation.</summary>
    public void EnterShared()
    {
        lock (_sync)
        {
            while (_exclusive)
            {
                _ = Monitor.Wait(_sync);
            }

            _operations++;
        }
    }

    /// <summary>Ends an operation.</summary>
    public void ExitShared()
    {
        lock (_sync)
        {
            _operations--;
            Monitor.PulseAll(_sync);
        }
    }

    /// <summary>Waits until no other operation runs, and then starts the exclusive operation.</summary>
    public void EnterExclusive()
    {
        lock (_sync)
        {
            while (_exclusive)
            {
                _ = Monitor.Wait(_sync);
            }

            _exclusive = true;
            while (_operations > 0)
            {
                _ = Monitor.Wait(_sync);
            }
        }
    }

    /// <summary>Ends the exclusive operation.</summary>
    public void ExitExclusive()
    {
        lock (_sync)
        {
            _exclusive = false;
            Monitor.PulseAll(_sync);
        }
    }
}
