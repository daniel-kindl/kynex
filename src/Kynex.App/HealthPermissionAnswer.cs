namespace Kynex.App;

/// <summary>The answer to the Health Connect permission request.</summary>
public enum HealthPermissionAnswer
{
    /// <summary>The user granted each permission of the sync.</summary>
    Granted = 0,

    /// <summary>A permission is missing, and Android can show the request again.</summary>
    Denied = 1,

    /// <summary>
    /// A permission is missing, and Android shows no more request for it, for example after the user denied it twice. Kynex
    /// decided this before the request and showed no request. Only the Health Connect permission screen of Kynex can allow
    /// it. A request that Android showed never gives this answer.
    /// </summary>
    NoPrompt = 2,
}
