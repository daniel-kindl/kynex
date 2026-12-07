using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// The Android installer (R-048). The installation always needs the confirmation of the user in the Android installer.
/// Kynex never installs silently.
/// </summary>
public interface IPackageInstallerAccess
{
    /// <summary>Gets a value indicating whether Android allows Kynex to install apps.</summary>
    bool CanRequestInstalls { get; }

    /// <summary>Opens the Android settings screen where the user allows Kynex to install apps.</summary>
    void OpenInstallSettings();

    /// <summary>
    /// Hands the pending APK to the Android installer. The installer then asks the user to confirm. The host reports the
    /// answer with <see cref="UpdateCenter.OnInstallerFinished"/>, unless Android replaces the app.
    /// </summary>
    /// <param name="cancellationToken">Cancels the handoff.</param>
    /// <returns>True when the installer has the APK.</returns>
    Task<bool> InstallPendingAsync(CancellationToken cancellationToken);
}
