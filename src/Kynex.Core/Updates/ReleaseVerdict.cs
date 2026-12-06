namespace Kynex.Core.Updates;

/// <summary>The result of the evaluation of one candidate release.</summary>
/// <param name="Release">The candidate.</param>
/// <param name="Manifest">The verified manifest, or null when the signature or the form was rejected.</param>
/// <param name="Rejection">The reason why Kynex does not offer the release, or null when it can offer it.</param>
internal sealed record ReleaseVerdict(StableRelease Release, UpdateManifest? Manifest, ReleaseRejection? Rejection);
