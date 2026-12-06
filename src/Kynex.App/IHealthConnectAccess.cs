using System.Threading.Tasks;

namespace Kynex.App;

/// <summary>Asks the user for the Health Connect permissions that the sync uses. The Android host implements it.</summary>
public interface IHealthConnectAccess
{
    /// <summary>Shows the Health Connect permission request.</summary>
    /// <returns>A task that completes when the user answered, with the answer.</returns>
    Task<HealthPermissionAnswer> RequestAsync();

    /// <summary>
    /// Opens the Health Connect permission screen of Kynex, where the user can allow each permission. Use it when Android
    /// shows no more permission request.
    /// </summary>
    void OpenSettings();
}
