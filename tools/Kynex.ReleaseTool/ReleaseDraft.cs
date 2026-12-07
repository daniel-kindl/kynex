namespace Kynex.ReleaseTool;

/// <summary>A downloaded draft release.</summary>
/// <param name="Folder">The folder with each asset of the draft and no other file.</param>
/// <param name="Tag">The tag of the draft.</param>
/// <param name="Notes">The release notes.</param>
internal sealed record ReleaseDraft(string Folder, string Tag, string Notes);
