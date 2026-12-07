using System.Collections.Generic;

namespace Kynex.ReleaseTool;

/// <summary>The canonical manifest source for the owner to sign, or why the tool did not write it.</summary>
/// <param name="Bytes">The manifest bytes, or null when there is a problem.</param>
/// <param name="Problems">The problems.</param>
internal sealed record ManifestDraft(byte[]? Bytes, IReadOnlyList<ReleaseProblem> Problems);
