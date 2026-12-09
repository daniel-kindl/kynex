using System.Collections.Generic;

namespace Kynex.ReleaseTool;

/// <summary>The inputs of the prepare command.</summary>
/// <param name="Csproj">The text of the Android project file.</param>
/// <param name="Changelog">The text of CHANGELOG.md.</param>
/// <param name="MergedTags">The tags that HEAD contains. The latest vX.Y.Z tag among them is the previous release.</param>
/// <param name="AllTags">Each tag of the repository, to refuse a tag that exists.</param>
/// <param name="Commits">The commits since the previous release, or each commit when there is no release tag.</param>
/// <param name="Bump">The requested bump.</param>
internal sealed record PrepareRequest(
    string Csproj,
    string Changelog,
    IReadOnlyList<string> MergedTags,
    IReadOnlyList<string> AllTags,
    IReadOnlyList<ReleaseCommit> Commits,
    VersionBump Bump);
