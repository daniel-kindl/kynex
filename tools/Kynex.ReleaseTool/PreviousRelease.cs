namespace Kynex.ReleaseTool;

/// <summary>The signed manifest of the newest published stable release.</summary>
/// <param name="Manifest">The manifest bytes.</param>
/// <param name="Signature">The detached signature.</param>
internal sealed record PreviousRelease(byte[] Manifest, byte[] Signature);
