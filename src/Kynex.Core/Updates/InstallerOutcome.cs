namespace Kynex.Core.Updates;

/// <summary>The answer of the Android installer when it does not replace the app.</summary>
public enum InstallerOutcome
{
    /// <summary>The user cancelled the installation.</summary>
    Cancelled = 0,

    /// <summary>The installer failed or did not accept the APK.</summary>
    Failed = 1,
}
