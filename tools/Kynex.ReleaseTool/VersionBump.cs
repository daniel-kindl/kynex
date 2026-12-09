namespace Kynex.ReleaseTool;

/// <summary>The version bump of a release.</summary>
internal enum VersionBump
{
    /// <summary>Select the bump from the conventional commit titles.</summary>
    Auto = 0,

    /// <summary>Raise the patch part.</summary>
    Patch = 1,

    /// <summary>Raise the minor part and set the patch part to 0.</summary>
    Minor = 2,

    /// <summary>Raise the major part and set the minor and patch parts to 0.</summary>
    Major = 3,
}
