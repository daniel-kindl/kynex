using System;
using System.Linq;
using Kynex.App.Presentation;
using Kynex.Core.Backup;

namespace Kynex.App.Screens;

/// <summary>An item that has a different version on the phone and in the backup. The user chooses one before the restore.</summary>
/// <param name="key">The record of the item.</param>
/// <param name="title">The title of the item.</param>
/// <param name="detail">The detail, or an empty text.</param>
/// <param name="names">The accessible names of the three choices.</param>
/// <param name="changed">Called after the user changed the choice.</param>
internal sealed class ConflictItem(RecordKey key, string title, string detail, (string KeepLocal, string UseBackup, string KeepBoth) names, Action changed)
    : ObservableObject
{
    /// <summary>Gets the record of the item.</summary>
    public RecordKey Key { get; } = key;

    /// <summary>Gets the title of the item.</summary>
    public string Title { get; } = title;

    /// <summary>Gets the detail, or an empty text.</summary>
    public string Detail { get; } = detail;

    /// <summary>Gets a value indicating whether the item has a detail.</summary>
    public bool HasDetail => Detail.Length > 0;

    /// <summary>Gets a value indicating whether the user can keep both versions.</summary>
    public bool CanKeepBoth { get; } = RestorePreview.Choices(key.Kind).Contains(ConflictChoice.KeepBoth);

    /// <summary>Gets the accessible name of the choice that keeps the version on the phone.</summary>
    public string KeepLocalName { get; } = names.KeepLocal;

    /// <summary>Gets the accessible name of the choice that uses the version in the backup.</summary>
    public string UseBackupName { get; } = names.UseBackup;

    /// <summary>Gets the accessible name of the choice that keeps both versions.</summary>
    public string KeepBothName { get; } = names.KeepBoth;

    /// <summary>Gets the chosen version, or null.</summary>
    public ConflictChoice? Choice
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsKeepLocal));
                OnPropertyChanged(nameof(IsUseBackup));
                OnPropertyChanged(nameof(IsKeepBoth));
                changed();
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether the user keeps the version on the phone.</summary>
    public bool IsKeepLocal
    {
        get => Choice == ConflictChoice.KeepLocal;
        set => Choose(value, ConflictChoice.KeepLocal);
    }

    /// <summary>Gets or sets a value indicating whether the user uses the version in the backup.</summary>
    public bool IsUseBackup
    {
        get => Choice == ConflictChoice.UseBackup;
        set => Choose(value, ConflictChoice.UseBackup);
    }

    /// <summary>Gets or sets a value indicating whether the user keeps both versions.</summary>
    public bool IsKeepBoth
    {
        get => Choice == ConflictChoice.KeepBoth;
        set => Choose(value, ConflictChoice.KeepBoth);
    }

    private void Choose(bool selected, ConflictChoice choice)
    {
        if (selected)
        {
            Choice = choice;
        }
    }
}
