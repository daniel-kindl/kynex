using System.Threading.Tasks;

namespace Kynex.App;

/// <summary>Asks the user for the Bluetooth permissions that heart rate capture needs. The Android host implements it.</summary>
public interface IBluetoothAccess
{
    /// <summary>Asks the user for the permissions.</summary>
    /// <returns>A task that completes when the user answered.</returns>
    Task RequestAsync();
}
