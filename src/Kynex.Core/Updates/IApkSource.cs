using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// Opens the APK asset of a release for a download (UPD-001 step 5). An adapter sends an unauthenticated HTTPS GET to the
/// official download URL and follows only the allowed redirects. It reports a network, HTTP or format failure as a failed
/// response and does not throw for it. Only a cancellation throws.
/// </summary>
public interface IApkSource
{
    /// <summary>Opens the APK.</summary>
    /// <param name="apk">The APK asset.</param>
    /// <param name="range">The range to resume from, or null for the whole file.</param>
    /// <param name="cancellationToken">Cancels the request and the read of the body.</param>
    /// <returns>The response. The caller disposes it.</returns>
    Task<ApkResponse> OpenAsync(ReleaseAsset apk, ApkRange? range, CancellationToken cancellationToken);
}
