using System;
using System.IO;
using Avalonia.Android;
using Avalonia.Controls;
using Kynex.App;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// The place of the workout store and of its recovery snapshot, and the recovery view for a store that does not open
/// (R-050, UPD-001 step 8). The snapshot is in the no-backup folder, so Android system backup does not copy it.
/// </summary>
internal static class StoreRecoveryHost
{
    private static readonly Lazy<MigrationRecovery> s_recovery = new(CreateRecovery);

    /// <summary>Gets the path of the workout store.</summary>
    /// <exception cref="InvalidOperationException">The app files folder is not available.</exception>
    public static string DatabasePath
    {
        get
        {
            string folder = global::Android.App.Application.Context.FilesDir?.AbsolutePath ?? throw new InvalidOperationException("The app files folder is not available.");
            return Path.Combine(folder, "kynex.db");
        }
    }

    /// <summary>Gets the recovery snapshot of the workout store, in the no-backup folder of the app.</summary>
    public static MigrationRecovery Recovery => s_recovery.Value;

    /// <summary>
    /// Opens the services of the process. When the store does not open, the activity shows the recovery view. Try again in the view
    /// starts the activity again, which opens the store again.
    /// </summary>
    /// <param name="activity">The activity that shows the view.</param>
    /// <returns>True when the store did not open and the activity shows the recovery view.</returns>
    public static bool ShowIfStoreFails(AvaloniaMainActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        try
        {
            _ = AppHost.Services;
            return false;
        }
        catch (StoreMigrationException failure)
        {
            // The store logged the failure.
            activity.Content = CreateView(failure, activity.Recreate);
            return true;
        }
    }

    /// <summary>
    /// Creates the recovery view for a store that does not open. The view offers the recovery copy only when an
    /// update did not complete, and it can try again unless the data comes from a newer version.
    /// </summary>
    /// <param name="failure">The failure of the open.</param>
    /// <param name="retry">Opens the store again, for example by a new start of the activity.</param>
    /// <returns>The view.</returns>
    private static Control CreateView(StoreMigrationException failure, Action retry)
    {
        ArgumentNullException.ThrowIfNull(failure);
        StoreProblem problem = failure.Reason switch
        {
            StoreMigrationFailure.StepFailed => StoreProblem.UpdateFailed,
            StoreMigrationFailure.LowStorage => StoreProblem.LowStorage,
            StoreMigrationFailure.NewerSchema => StoreProblem.NewerData,
            StoreMigrationFailure.OpenFailed or StoreMigrationFailure.SnapshotFailed => StoreProblem.Unknown,
            _ => StoreProblem.Unknown,
        };
        MigrationRecovery recovery = Recovery;
        return WorkoutApp.CreateStoreErrorView(new StoreRecovery(problem)
        {
            RecoveryCopyPath = recovery.IsMigrationPending && recovery.HasSnapshot ? recovery.SnapshotPath : null,
            Retry = problem == StoreProblem.NewerData ? null : retry,
        });
    }

    private static MigrationRecovery CreateRecovery()
    {
        string folder = global::Android.App.Application.Context.NoBackupFilesDir?.AbsolutePath ?? throw new InvalidOperationException("The no-backup files folder is not available.");
        return new MigrationRecovery(Path.Combine(folder, "recovery"), FreeBytes);
    }

    private static long FreeBytes(string path)
    {
        using global::Android.OS.StatFs stats = new(path);
        return stats.AvailableBytes;
    }
}
