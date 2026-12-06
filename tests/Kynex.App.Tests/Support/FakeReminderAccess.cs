using System.Threading.Tasks;

namespace Kynex.App.Tests.Support;

/// <summary>Counts the requests for the notification permission. The test sets what the user answers.</summary>
internal sealed class FakeReminderAccess : IReminderAccess
{
    public int Requests { get; private set; }

    public bool NotificationsAllowed { get; set; } = true;

    /// <summary>Gets or sets whether a request makes the notifications allowed, as a user who agrees does.</summary>
    public bool GrantOnRequest { get; set; }

    public Task RequestAsync()
    {
        Requests++;
        if (GrantOnRequest)
        {
            NotificationsAllowed = true;
        }

        return Task.CompletedTask;
    }
}
