using System.Threading.Tasks;
using Kynex.Core.HealthSync;

namespace Kynex.App.Tests.Support;

/// <summary>Answers the Health Connect permission request with the permissions that a test chose.</summary>
/// <param name="platform">The fake Health Connect that gets the answer.</param>
internal sealed class FakeHealthAccess(FakeHealthPlatform platform) : IHealthConnectAccess
{
    public int Requests { get; private set; }

    public int SettingsOpened { get; private set; }

    /// <summary>Gets or sets the permissions that the user grants at the next request.</summary>
    public HealthPermissions Answer { get; set; } = HealthPermissions.All;

    /// <summary>
    /// Gets or sets a value indicating whether Android shows the request. With no request, nothing changes, and the
    /// answer is <see cref="HealthPermissionAnswer.NoPrompt"/> while a permission is missing. A request that shows
    /// answers only granted or denied, as the Android access does (issue #72).
    /// </summary>
    public bool Prompts { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether a request that is not granted gives no rationale before or after it, so
    /// that the answer is <see cref="HealthPermissionAnswer.NoRationale"/>.
    /// </summary>
    public bool NoRationale { get; set; }

    /// <summary>Gets or sets a value indicating whether Android opens the Health Connect settings.</summary>
    public bool OpensSettings { get; set; } = true;

    public Task<HealthPermissionAnswer> RequestAsync()
    {
        Requests++;
        if (Prompts)
        {
            platform.Granted = Answer;
        }

        return Task.FromResult((platform.Granted == HealthPermissions.All, Prompts) switch
        {
            (true, _) => HealthPermissionAnswer.Granted,
            (false, true) => NoRationale ? HealthPermissionAnswer.NoRationale : HealthPermissionAnswer.Denied,
            (false, false) => HealthPermissionAnswer.NoPrompt,
        });
    }

    public bool OpenSettings()
    {
        SettingsOpened++;
        return OpensSettings;
    }
}
