namespace Kynex.ReleaseTool;

/// <summary>The bytes of a signed ledger envelope, or why the tool did not write them.</summary>
/// <param name="Bytes">The envelope bytes, or null when there is a problem.</param>
/// <param name="Problem">The problem, or None.</param>
internal sealed record EnvelopePlan(byte[]? Bytes, ReleaseProblem Problem);
