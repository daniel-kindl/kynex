using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>The Android side of the updater: the installed app, the APK file, the install permission and the installer.</summary>
public interface IUpdateDevice
{
    /// <summary>Gets the path of the downloaded APK, in a folder of the app.</summary>
    string ApkPath { get; }

    /// <summary>Gets a value indicating whether Android lets Kynex ask to install an app.</summary>
    bool CanRequestInstalls { get; }

    /// <summary>Reads the installed app.</summary>
    /// <returns>The installed app, or null when Android does not give its package, version or one signer.</returns>
    InstalledApp? ReadInstalled();

    /// <summary>Reads the APK file with the package manager. Android reads it only. It installs nothing.</summary>
    /// <param name="path">The APK file.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>What Android read, or null when it could not read the file.</returns>
    Task<ApkFacts?> InspectAsync(string path, CancellationToken cancellationToken);

    /// <summary>Opens the Android setting that lets Kynex install apps.</summary>
    void OpenInstallSettings();

    /// <summary>
    /// Gives the APK to the Android installer in a session that needs the user action, so Android always asks. The result
    /// comes later through <see cref="Updater.OnInstallerFinished"/>, with the same session.
    /// </summary>
    /// <param name="path">The verified APK file.</param>
    /// <param name="committing">Gets the session before the commit, so its first result already finds it.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>True when the installer has the APK.</returns>
    Task<bool> InstallAsync(string path, Action<int> committing, CancellationToken cancellationToken);
}
