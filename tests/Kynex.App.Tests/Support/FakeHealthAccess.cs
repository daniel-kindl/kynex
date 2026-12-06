using System.Threading.Tasks;
using Kynex.Core.HealthSync;

namespace Kynex.App.Tests.Support;

/// <summary>Answers the Health Connect permission request with the permissions that a test chose.</summary>
/// <param name="platform">The fake Health Connect that gets the answer.</param>
internal sealed class FakeHealthAccess(FakeHealthPlatform platform) : IHealthConnectAccess
{
    public int Requests { get; private set; }

    /// <summary>Gets or sets the permissions that the user grants at the next request.</summary>
    public HealthPermissions Answer { get; set; } = HealthPermissions.All;

    public Task RequestAsync()
    {
        Requests++;
        platform.Granted = Answer;
        return Task.CompletedTask;
    }
}
