namespace Kynex.ReleaseTool;

/// <summary>A commit since the latest release tag.</summary>
/// <param name="Title">The first line of the commit message.</param>
/// <param name="Body">The rest of the commit message.</param>
internal sealed record ReleaseCommit(string Title, string Body);
