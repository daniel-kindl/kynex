using System;

namespace Kynex.Core.Updates;

/// <summary>The parts of the host that the installation needs.</summary>
/// <param name="Workouts">Tells whether a workout is open.</param>
/// <param name="Inspector">Reads the pending APK.</param>
/// <param name="Installer">The Android installer.</param>
/// <param name="MigrationBytes">Gives the free space that the first start of the new version needs for its recovery snapshot.</param>
public sealed record InstallPorts(IOpenWorkoutProbe Workouts, IApkInspector Inspector, IPackageInstallerAccess Installer, Func<long> MigrationBytes);
