using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Tests;

internal sealed class FakeApkDownloader : IApkDownloader
{
    public DownloadOutcome Outcome { get; set; } = DownloadOutcome.Done;

    public int Calls { get; private set; }

    public bool WaitsForCancel { get; set; }

    public double Progress { get; set; }

    public Action? During { get; set; }

    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<DownloadOutcome> DownloadAsync(ReleaseAsset asset, string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        Calls++;
        await File.WriteAllBytesAsync(path, [1, 2, 3], cancellationToken).ConfigureAwait(false);
        progress.Report(Progress);
        During?.Invoke();
        if (WaitsForCancel)
        {
            Started.SetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        return Outcome;
    }
}
