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

    /// <summary>
    /// A permission is missing after a request, and Android gave no rationale for it before or after the request. The user
    /// closed the request, or Android showed none for a permission that Kynex has no record of. Kynex cannot tell which,
    /// so it opens no other screen and tells the user where to allow the access.
    /// </summary>
    NoRationale = 3,
}
