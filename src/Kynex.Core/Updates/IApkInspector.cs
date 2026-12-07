using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>Reads the facts of the pending APK file with the Android package manager.</summary>
public interface IApkInspector
{
    /// <summary>Reads the pending APK.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The facts, or null when Android cannot read the file.</returns>
    Task<ApkFacts?> InspectPendingAsync(CancellationToken cancellationToken);
}
