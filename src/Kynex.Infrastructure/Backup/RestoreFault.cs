namespace Kynex.Infrastructure.Backup;

/// <summary>What a test does at a stage of a restore.</summary>
internal enum RestoreFault
{
    /// <summary>The restore goes on.</summary>
    None = 0,

    /// <summary>The restore stops with no clean-up, as when the process ends.</summary>
    Stop = 1,

    /// <summary>The restore fails with an I/O error.</summary>
    Fail = 2,
}
