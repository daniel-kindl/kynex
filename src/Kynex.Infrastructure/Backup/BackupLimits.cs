namespace Kynex.Infrastructure.Backup;

/// <summary>
/// The limits that a backup file must keep (BK-001 step 5). The reader counts the real bytes, so a false size in the ZIP
/// directory cannot pass a limit. A test uses small limits.
/// </summary>
/// <param name="FileBytes">The largest file, encrypted or not.</param>
/// <param name="UncompressedBytes">The largest sum of the uncompressed entries.</param>
/// <param name="ManifestBytes">The largest manifest entry.</param>
/// <param name="LibraryBytes">The largest library entry.</param>
/// <param name="LineBytes">The largest line of the workouts entry: one workout with its ledger.</param>
/// <param name="CompressionRatio">The largest ratio of uncompressed to compressed bytes of one entry.</param>
/// <param name="Workouts">The largest number of workouts.</param>
/// <param name="EntriesPerWorkout">The largest number of heart rate entries of one workout.</param>
internal sealed record BackupLimits(
    long FileBytes,
    long UncompressedBytes,
    int ManifestBytes,
    int LibraryBytes,
    int LineBytes,
    int CompressionRatio,
    int Workouts,
    int EntriesPerWorkout)
{
    private const long MEBIBYTE = 1024 * 1024;

    /// <summary>Gets the limits of the app.</summary>
    public static BackupLimits Default { get; } = new(
        FileBytes: 512 * MEBIBYTE,
        UncompressedBytes: 2048 * MEBIBYTE,
        ManifestBytes: (int)MEBIBYTE,
        LibraryBytes: (int)(64 * MEBIBYTE),
        LineBytes: (int)(64 * MEBIBYTE),
        CompressionRatio: 200,
        Workouts: 100_000,
        EntriesPerWorkout: 1_000_000);
}
