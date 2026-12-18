using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>Downloads the APK of a release.</summary>
public interface IApkDownloader
{
    /// <summary>Downloads the asset to the file and checks its size and digest.</summary>
    /// <param name="asset">The APK asset.</param>
    /// <param name="path">The file to write. An existing file is replaced.</param>
    /// <param name="progress">Gets the share of the download that completed, from 0 to 1.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>The outcome. A file that is not <see cref="DownloadOutcome.Done"/> must not be used.</returns>
    /// <exception cref="OperationCanceledException">The download was cancelled.</exception>
    Task<DownloadOutcome> DownloadAsync(ReleaseAsset asset, string path, IProgress<double> progress, CancellationToken cancellationToken);
}
