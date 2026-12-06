using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Kynex.Core.Backup;

namespace Kynex.Tests;

/// <summary>Keeps each backup outcome as text, in order.</summary>
internal sealed class RecordingBackupListener : IBackupListener
{
    private readonly Lock _gate = new();
    private readonly List<string> _events = [];

    public IReadOnlyList<string> Events
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    public void OnExported(BackupSummary summary)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"exported encrypted={summary.IsEncrypted} workouts={summary.Counts.Workouts}"));
    }

    public void OnExportFailed(BackupFailure failure)
    {
        Add("export failed " + failure);
    }

    public void OnCheckFailed(BackupFailure failure)
    {
        Add("check failed " + failure);
    }

    public void OnRestored(RestoreMode mode, int written, int deleted)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"restored {mode} written={written} deleted={deleted}"));
    }

    public void OnRestoreFailed(BackupFailure failure)
    {
        Add("restore failed " + failure);
    }

    public void OnRecovered(RestoreRecovery recovery)
    {
        Add("recovered " + recovery);
    }

    private void Add(string text)
    {
        lock (_gate)
        {
            _events.Add(text);
        }
    }
}
