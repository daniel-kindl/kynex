using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>What the banner and the update screen use of the updater. <see cref="UpdateCenter"/> is the implementation.</summary>
public interface IUpdateCenter
{
    /// <summary>Occurs when <see cref="Snapshot"/> changes. It can occur on any thread.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the state for the banner and the update screen.</summary>
    UpdateSnapshot Snapshot { get; }

    /// <summary>Runs an update check. It never starts a download.</summary>
    /// <param name="trigger">What started the check.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The status.</returns>
    Task<UpdateStatus> CheckAsync(UpdateCheckTrigger trigger, CancellationToken cancellationToken);

    /// <summary>Hides the banner for the version that it shows.</summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes after the save.</returns>
    Task DismissBannerAsync(CancellationToken cancellationToken);

    /// <summary>Turns the optional notification about a new version on or off.</summary>
    /// <param name="enabled">True to post the notification.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes after the save.</returns>
    Task SetNotificationsAsync(bool enabled, CancellationToken cancellationToken);

    /// <summary>Stores the consent of the user for one release and schedules the transfer. Only a tap calls it.</summary>
    /// <param name="chosen">The candidate that the user chose.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>True when the transfer is scheduled.</returns>
    Task<bool> RequestDownloadAsync(UpdateCandidate chosen, CancellationToken cancellationToken);

    /// <summary>
    /// Runs the checks before the installation and hands the pending APK to the Android installer. Only a tap calls it.
    /// The Android installer then asks the user to confirm.
    /// </summary>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>None when the installer has the APK, or why Kynex did not hand it over.</returns>
    Task<InstallFailure> InstallAsync(CancellationToken cancellationToken);

    /// <summary>Opens the Android settings screen where the user allows Kynex to install apps.</summary>
    void OpenInstallSettings();

    /// <summary>Cancels the download and removes its files and the consent.</summary>
    /// <param name="cancellationToken">Cancels the wait for the transfer to stop.</param>
    /// <returns>A task that completes after the removal.</returns>
    Task CancelDownloadAsync(CancellationToken cancellationToken);
}
