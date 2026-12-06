using System.Threading.Tasks;

namespace Kynex.App;

/// <summary>Asks the user for the Health Connect permissions that the sync uses. The Android host implements it.</summary>
public interface IHealthConnectAccess
{
    /// <summary>Shows the Health Connect permission request.</summary>
    /// <returns>A task that completes when the user answered.</returns>
    Task RequestAsync();
}
