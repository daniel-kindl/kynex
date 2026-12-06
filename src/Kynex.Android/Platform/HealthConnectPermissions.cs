using System.Linq;
using Android.Content;
using Android.Content.PM;
using Kynex.Core.HealthSync;
using PlatformPermissions = Android.Health.Connect.HealthPermissions;

namespace Kynex.Android.Platform;

/// <summary>
/// The Health Connect permissions of the sync (HC-001): write exercise sessions, write heart rate and read exercise
/// sessions. The smoke check uses its own heart rate permissions.
/// </summary>
internal static class HealthConnectPermissions
{
    /// <summary>Gets the permissions that the sync asks for.</summary>
    public static string[] Requested { get; } =
    [
        PlatformPermissions.WriteExercise,
        PlatformPermissions.WriteHeartRate,
        PlatformPermissions.ReadExercise,
    ];

    /// <summary>Gets the write permissions of the export.</summary>
    public static string[] Export { get; } = [PlatformPermissions.WriteExercise, PlatformPermissions.WriteHeartRate];

    /// <summary>Gets the read permission of the import.</summary>
    public static string[] Import { get; } = [PlatformPermissions.ReadExercise];

    /// <summary>Reads which permissions of the sync the user granted.</summary>
    /// <param name="context">The context.</param>
    /// <returns>The granted permissions.</returns>
    public static HealthPermissions Granted(Context context)
    {
        HealthPermissions granted = HealthPermissions.None;
        granted |= IsGranted(context, PlatformPermissions.WriteExercise) ? HealthPermissions.ExerciseWrite : HealthPermissions.None;
        granted |= IsGranted(context, PlatformPermissions.WriteHeartRate) ? HealthPermissions.HeartRateWrite : HealthPermissions.None;
        granted |= IsGranted(context, PlatformPermissions.ReadExercise) ? HealthPermissions.ExerciseRead : HealthPermissions.None;
        return granted;
    }

    /// <summary>
    /// Keeps a permission failure only when a permission is missing. With each permission granted, Android refused the
    /// call for another reason, for example because the app is in the background, so a later attempt can succeed.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="failure">The failure of the call.</param>
    /// <param name="permissions">The permissions that the call needs.</param>
    /// <returns>The failure to report.</returns>
    public static HealthFailure Settle(Context context, HealthFailure failure, string[] permissions)
    {
        return failure == HealthFailure.PermissionDenied && permissions.All(permission => IsGranted(context, permission)) ? HealthFailure.Transient : failure;
    }

    private static bool IsGranted(Context context, string permission)
    {
        return context.CheckSelfPermission(permission) == Permission.Granted;
    }
}
