namespace Kynex.Core.Updates;

/// <summary>The state of the updater for the banner and the update screen.</summary>
public sealed record UpdateSnapshot
{
    /// <summary>Gets the state before the first check.</summary>
    public static UpdateSnapshot Initial { get; } = new();

    /// <summary>Gets the status of the last check, or null.</summary>
    public UpdateStatus? Status { get; init; }

    /// <summary>Gets what the updater does now.</summary>
    public UpdatePhase Phase { get; init; }

    /// <summary>Gets a value indicating whether a check runs.</summary>
    public bool IsChecking { get; init; }

    /// <summary>Gets why the last download did not start or did not complete, or none.</summary>
    public DownloadFailure Failure { get; init; }

    /// <summary>Gets the measured progress of the transfer, or null.</summary>
    public DownloadProgress? Progress { get; init; }

    /// <summary>Gets the stored download, partial or verified, or null.</summary>
    public DownloadRecord? Download { get; init; }

    /// <summary>Gets what the installation does now.</summary>
    public InstallPhase Install { get; init; }

    /// <summary>Gets why the last installation did not start or did not complete, or none.</summary>
    public InstallFailure InstallFailure { get; init; }

    /// <summary>Gets the preferences of the user.</summary>
    public UpdatePreferences Preferences { get; init; } = UpdatePreferences.Default;

    /// <summary>Gets the release that Kynex can offer, or null.</summary>
    public UpdateCandidate? Candidate => Status?.Candidate;

    /// <summary>Gets a value indicating whether the banner shows: a candidate is offered and the user did not dismiss its version.</summary>
    public bool IsBannerVisible => Candidate is { } candidate
        && !string.Equals(candidate.Manifest.Version.ToString(), Preferences.DismissedVersion, System.StringComparison.Ordinal);
}
