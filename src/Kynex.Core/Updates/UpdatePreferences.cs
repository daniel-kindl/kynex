namespace Kynex.Core.Updates;

/// <summary>The choices of the user about updates (R-045). They hold only public release identities.</summary>
public sealed record UpdatePreferences
{
    /// <summary>Gets the default choices: no banner dismissed, no notification, no download asked for.</summary>
    public static UpdatePreferences Default { get; } = new();

    /// <summary>Gets the version whose banner the user dismissed, or null. A newer version shows the banner again.</summary>
    public string? DismissedVersion { get; init; }

    /// <summary>Gets a value indicating whether Kynex posts a system notification for a new version. It is off by default.</summary>
    public bool NotificationsEnabled { get; init; }

    /// <summary>Gets the last version that Kynex posted a notification for, or null.</summary>
    public string? NotifiedVersion { get; init; }

    /// <summary>
    /// Gets the manifest digest of the release that the user asked to download, or null. Only an explicit tap sets it.
    /// The transfer job downloads only this release.
    /// </summary>
    public string? ConsentedDigest { get; init; }

    /// <summary>Gets the tag of the release that the user asked to download, or null. It is for the diagnostic events.</summary>
    public string? ConsentedTag { get; init; }
}
