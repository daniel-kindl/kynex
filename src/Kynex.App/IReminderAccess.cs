using System.Threading.Tasks;

namespace Kynex.App;

/// <summary>
/// Asks the user to allow the notifications that reminders need. Reminders are off until the user turns them on, so the
/// app asks at that moment and not before. The Android host implements it.
/// </summary>
public interface IReminderAccess
{
    /// <summary>Gets a value indicating whether the user allows the notifications of Kynex now.</summary>
    bool NotificationsAllowed { get; }

    /// <summary>Asks the user to allow the notifications. The platform can show no question when the user denied it before.</summary>
    /// <returns>A task that completes when the user answered.</returns>
    Task RequestAsync();
}
