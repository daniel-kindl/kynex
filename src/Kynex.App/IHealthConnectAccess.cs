using System.Threading.Tasks;

namespace Kynex.App;

/// <summary>Asks the user for the Health Connect permissions that the sync uses. The Android host implements it.</summary>
public interface IHealthConnectAccess
{
    /// <summary>
    /// Shows the Health Connect permission request. When Android shows no request, it completes at once with
    /// <see cref="HealthPermissionAnswer.NoPrompt"/> and shows nothing.
    /// </summary>
    /// <returns>A task that completes when the user answered, with the answer.</returns>
    Task<HealthPermissionAnswer> RequestAsync();

    /// <summary>
    /// Opens the Health Connect settings, where the user can allow each permission of Kynex. Use it when Android shows no
    /// more permission request.
    /// </summary>
    /// <returns>True when a screen opened, or false when Android refused to open one.</returns>
    bool OpenSettings();
}
