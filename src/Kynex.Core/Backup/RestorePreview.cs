using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Backup;

/// <summary>What a restore will do with each record, before the user confirms it. Nothing has changed yet.</summary>
/// <param name="mode">The restore mode.</param>
/// <param name="items">The records that the restore compares, apart from the local records that a merge keeps.</param>
/// <param name="backup">The digest of the file.</param>
/// <param name="local">The digest of the phone.</param>
public sealed class RestorePreview(RestoreMode mode, IReadOnlyList<RestoreItem> items, HistoryDigest backup, HistoryDigest local)
{
    private static readonly ConflictChoice[] s_allChoices = [ConflictChoice.KeepLocal, ConflictChoice.UseBackup, ConflictChoice.KeepBoth];
    private static readonly ConflictChoice[] s_singleChoices = [ConflictChoice.KeepLocal, ConflictChoice.UseBackup];

    /// <summary>Gets the restore mode.</summary>
    public RestoreMode Mode { get; } = mode;

    /// <summary>Gets the records that the restore compares.</summary>
    public IReadOnlyList<RestoreItem> Items { get; } = items;

    /// <summary>Gets the records that need a choice of the user.</summary>
    public IReadOnlyList<RestoreItem> Conflicts => [.. Items.Where(static item => item.Action == RestoreAction.Conflict)];

    /// <summary>Gets the digest of the file.</summary>
    public HistoryDigest Backup { get; } = backup;

    /// <summary>Gets the digest of the phone at the time of the preview.</summary>
    public HistoryDigest Local { get; } = local;

    /// <summary>Gives the choices for a conflict of a record kind.</summary>
    /// <param name="kind">The record kind.</param>
    /// <returns>The choices. The settings and the schedule have no Keep both.</returns>
    public static IReadOnlyList<ConflictChoice> Choices(RestoreKind kind)
    {
        return kind is RestoreKind.Settings or RestoreKind.Schedule ? s_singleChoices : s_allChoices;
    }

    /// <summary>Counts the records with an action.</summary>
    /// <param name="action">The action.</param>
    /// <returns>The count.</returns>
    public int Count(RestoreAction action)
    {
        return Items.Count(item => item.Action == action);
    }

    /// <summary>Counts the records of a kind with an action.</summary>
    /// <param name="kind">The record kind.</param>
    /// <param name="action">The action.</param>
    /// <returns>The count.</returns>
    public int Count(RestoreKind kind, RestoreAction action)
    {
        return Items.Count(item => item.Key.Kind == kind && item.Action == action);
    }
}
