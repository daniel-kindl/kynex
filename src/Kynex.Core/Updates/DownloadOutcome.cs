namespace Kynex.Core.Updates;

/// <summary>The end of an APK download.</summary>
public enum DownloadOutcome
{
    /// <summary>The file has the size and, when GitHub gives one, the digest of the asset.</summary>
    Done = 0,

    /// <summary>The address was refused, or the network or the server failed.</summary>
    Failed = 1,

    /// <summary>The file does not have the size or the digest of the asset.</summary>
    Mismatch = 2,
}
