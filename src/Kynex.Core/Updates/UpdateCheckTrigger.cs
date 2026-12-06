namespace Kynex.Core.Updates;

/// <summary>What started an update check (R-044).</summary>
public enum UpdateCheckTrigger
{
    /// <summary>The app started the check at launch or on its schedule. It waits for the cooldown.</summary>
    Scheduled = 0,

    /// <summary>The user asked for the check. It skips the cooldown and the backoff, but not a rate limit.</summary>
    Manual = 1,
}
