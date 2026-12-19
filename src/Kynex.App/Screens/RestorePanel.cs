using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Backup;

namespace Kynex.App.Screens;

/// <summary>
/// The restore part of the backup screen (R17): pick a file, type its password, look at the preview, choose a version
/// for each difference, and restore. Nothing changes before the user selects Restore, and a replace asks first.
/// </summary>
internal sealed class RestorePanel : ObservableObject
{
    private static readonly RestoreAction[] s_shownActions =
    [
        RestoreAction.Add,
        RestoreAction.Identical,
        RestoreAction.Conflict,
        RestoreAction.ReplaceLocal,
        RestoreAction.DeleteLocal,
        RestoreAction.AddTombstone,
        RestoreAction.DeletedOnPhone,
        RestoreAction.RemoveLocal,
    ];

    private readonly ScreenContext _context;
    private readonly BackupServices _backup;
    private readonly Func<Func<Task>, Task> _askReplace;
    private StagedBackup? _staged;
    private BackupContents? _contents;
    private RestorePreview? _preview;

    /// <summary>Initializes a new instance of the <see cref="RestorePanel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="backup">The backup services.</param>
    /// <param name="askReplace">Asks the user before a replace, and runs the restore after a yes.</param>
    public RestorePanel(ScreenContext context, BackupServices backup, Func<Func<Task>, Task> askReplace)
    {
        _context = context;
        _backup = backup;
        _askReplace = askReplace;
        ChooseCommand = new AsyncCommand(ChooseAsync);
        OpenCommand = new AsyncCommand(OpenAsync, () => NeedsPassword);
        MergeCommand = new AsyncCommand(() => ChangeModeAsync(RestoreMode.Merge), () => HasPreview);
        ReplaceCommand = new AsyncCommand(() => ChangeModeAsync(RestoreMode.Replace), () => HasPreview);
        RestoreCommand = new AsyncCommand(RestoreAsync, () => HasPreview && !ChoicesMissing);
        CancelCommand = new AsyncCommand(CancelAsync, () => _staged is not null);
    }

    /// <summary>Gets or sets the typed password of an encrypted file.</summary>
    public string Password
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the picked file needs its password.</summary>
    public bool NeedsPassword
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OpenCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether the preview shows.</summary>
    public bool HasPreview => _preview is not null;

    /// <summary>Gets a value indicating whether the preview is for a merge.</summary>
    public bool IsMerge => _preview?.Mode == RestoreMode.Merge;

    /// <summary>Gets a value indicating whether the preview is for a replace.</summary>
    public bool IsReplace => _preview?.Mode == RestoreMode.Replace;

    /// <summary>Gets the summary of the picked file.</summary>
    public string Summary
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the count of each change of the preview.</summary>
    public ObservableCollection<DetailLine> Counts { get; } = [];

    /// <summary>Gets the records that the restore adds, removes or replaces, by name.</summary>
    public ObservableCollection<NamedChange> Named { get; } = [];

    /// <summary>Gets a value indicating whether the preview names a record.</summary>
    public bool HasNamed => Named.Count > 0;

    /// <summary>Gets a value indicating whether the backup changes nothing.</summary>
    public bool ChangesNothing => _preview is { } preview && preview.Items.All(static item => item.Action is RestoreAction.Identical or RestoreAction.DeletedOnPhone);

    /// <summary>Gets the items that need a choice.</summary>
    public ObservableCollection<ConflictItem> Conflicts { get; } = [];

    /// <summary>Gets a value indicating whether an item needs a choice.</summary>
    public bool HasConflicts => Conflicts.Count > 0;

    /// <summary>Gets a value indicating whether an item has no chosen version.</summary>
    public bool ChoicesMissing => Conflicts.Any(static conflict => conflict.Choice is null);

    /// <summary>Gets the text of the last failure, or null.</summary>
    public string? Error
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    /// <summary>Gets a value indicating whether a failure shows.</summary>
    public bool HasError => Error is not null;

    /// <summary>Gets the text after a restore, or null.</summary>
    public string? Done
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasDone));
            }
        }
    }

    /// <summary>Gets a value indicating whether the text after a restore shows.</summary>
    public bool HasDone => Done is not null;

    /// <summary>Gets the command that asks for a file.</summary>
    public AsyncCommand ChooseCommand { get; }

    /// <summary>Gets the command that opens an encrypted file with the typed password.</summary>
    public AsyncCommand OpenCommand { get; }

    /// <summary>Gets the command that shows the preview of a merge.</summary>
    public AsyncCommand MergeCommand { get; }

    /// <summary>Gets the command that shows the preview of a replace.</summary>
    public AsyncCommand ReplaceCommand { get; }

    /// <summary>Gets the command that restores the file.</summary>
    public AsyncCommand RestoreCommand { get; }

    /// <summary>Gets the command that stops the restore and deletes the copy of the file.</summary>
    public AsyncCommand CancelCommand { get; }

    /// <summary>Asks for a file and copies it into the work folder. A file with a password asks for it.</summary>
    /// <returns>A task that completes when the screen shows the next step.</returns>
    public async Task ChooseAsync()
    {
        Stream? file = await _backup.Files.OpenAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        if (file is null)
        {
            return;
        }

        Reset();
        BackupResult<StagedBackup> staged;
        await using (file.ConfigureAwait(true))
        {
            staged = await _backup.Commands.StageAsync(file, ScreenContext.NoCancel).ConfigureAwait(true);
        }

        if (!staged.Succeeded)
        {
            Error = BackupText.Failure(_context.Formatter, staged.Failure);
            return;
        }

        _staged = staged.Value;
        CancelCommand.RaiseCanExecuteChanged();
        if (_staged!.IsEncrypted)
        {
            NeedsPassword = true;
            return;
        }

        await OpenAsync().ConfigureAwait(true);
    }

    private async Task OpenAsync()
    {
        if (_staged is null)
        {
            return;
        }

        BackupResult<BackupContents> contents = await _backup.Commands.OpenAsync(_staged, _staged.IsEncrypted ? Password : null, ScreenContext.NoCancel).ConfigureAwait(true);
        if (!contents.Succeeded)
        {
            if (contents.Failure != BackupFailure.WrongPassword)
            {
                // The commands deleted the copy of a file that is not valid.
                _staged = null;
                Reset();
            }

            Error = BackupText.Failure(_context.Formatter, contents.Failure);
            return;
        }

        Error = null;
        Password = string.Empty;
        NeedsPassword = false;
        _contents = contents.Value;
        BackupSummary summary = _contents!.Summary;
        Summary = _context.Formatter.Format(
            TextKey.RESTORE_SUMMARY,
            _context.Formatter.Date(summary.CreatedAt, _context.TimeZone),
            _context.Formatter.Count(summary.Counts.Workouts),
            _context.Formatter.Count(summary.Counts.Routines),
            _context.Formatter.Count(summary.Counts.CustomExercises));
        await ShowPreviewAsync(RestoreMode.Merge).ConfigureAwait(true);
    }

    private Task ChangeModeAsync(RestoreMode mode)
    {
        return _preview?.Mode == mode ? Task.CompletedTask : ShowPreviewAsync(mode);
    }

    private async Task ShowPreviewAsync(RestoreMode mode)
    {
        BackupResult<RestorePreview> preview = await _backup.Commands.PreviewAsync(_contents!, mode, ScreenContext.NoCancel).ConfigureAwait(true);
        if (!preview.Succeeded)
        {
            Error = BackupText.Failure(_context.Formatter, preview.Failure);
            return;
        }

        _preview = preview.Value!;
        Counts.Clear();
        foreach (RestoreAction action in s_shownActions.Where(action => _preview.Count(action) > 0))
        {
            Counts.Add(new DetailLine(BackupText.Count(_context.Formatter, action), _context.Formatter.Count(_preview.Count(action))));
        }

        Named.Clear();
        foreach (RestoreAction action in s_shownActions)
        {
            foreach (RestoreItem item in _preview.Items.Where(item => item.Action == action && IsNamed(item)))
            {
                Named.Add(new NamedChange(BackupText.Named(_context.Formatter, action), BackupText.Title(_context.Formatter, item, _context.TimeZone)));
            }
        }

        Conflicts.Clear();
        foreach (RestoreItem item in _preview.Conflicts)
        {
            Conflicts.Add(CreateConflict(item));
        }

        OnPreviewChanged();
    }

    /// <summary>
    /// Tells whether the preview names a record (plan D6 and D7): each record that the restore removes or replaces on the
    /// phone, and each added record that is not a workout. An added workout has a count only, so a restore on a new phone
    /// does not list each workout.
    /// </summary>
    /// <param name="item">The record in the preview.</param>
    /// <returns>True when the preview names the record.</returns>
    private static bool IsNamed(RestoreItem item)
    {
        return item.Action switch
        {
            RestoreAction.ReplaceLocal or RestoreAction.DeleteLocal or RestoreAction.RemoveLocal => true,
            RestoreAction.Add => item.Key.Kind != RestoreKind.Workout,
            RestoreAction.Identical or RestoreAction.Conflict or RestoreAction.DeletedOnPhone or RestoreAction.AddTombstone => false,
            _ => false,
        };
    }

    private ConflictItem CreateConflict(RestoreItem item)
    {
        string title = BackupText.Title(_context.Formatter, item, _context.TimeZone);
        return new ConflictItem(
            item.Key,
            title,
            item.BackupDeletes ? _context.Formatter.Format(TextKey.CONFLICT_BACKUP_DELETES) : string.Empty,
            (Name(title, TextKey.CHOICE_KEEP_LOCAL), Name(title, TextKey.CHOICE_USE_BACKUP), Name(title, TextKey.CHOICE_KEEP_BOTH)),
            OnChoiceChanged);
    }

    private string Name(string title, string choice)
    {
        return _context.Formatter.Format(TextKey.CHOICE_NAME, title, _context.Formatter.Format(choice));
    }

    private Task RestoreAsync()
    {
        return _preview?.Mode == RestoreMode.Replace ? _askReplace(RunRestoreAsync) : RunRestoreAsync();
    }

    private async Task RunRestoreAsync()
    {
        if (_staged is null || _preview is null)
        {
            return;
        }

        Dictionary<RecordKey, ConflictChoice> choices = Conflicts.ToDictionary(static conflict => conflict.Key, static conflict => conflict.Choice!.Value);
        BackupFailure failure = await _backup.Commands.RestoreAsync(_staged, RestorePlanner.Resolve(_preview, choices), ScreenContext.NoCancel).ConfigureAwait(true);
        if (failure == BackupFailure.Changed)
        {
            await ShowPreviewAsync(_preview.Mode).ConfigureAwait(true);
        }

        if (failure != BackupFailure.None)
        {
            Error = BackupText.Failure(_context.Formatter, failure);
            return;
        }

        _staged = null;
        Reset();

        // The restore may have replaced the setting Timer alerts, and the cues read it from memory.
        await _context.Services.LoadTimerAlertAsync().ConfigureAwait(true);
        Done = _context.Formatter.Format(TextKey.RESTORE_DONE);
    }

    private Task CancelAsync()
    {
        Reset();
        return Task.CompletedTask;
    }

    private void Reset()
    {
        if (_staged is not null)
        {
            _backup.Commands.Discard(_staged);
            _staged = null;
        }

        _contents = null;
        _preview = null;
        Password = string.Empty;
        NeedsPassword = false;
        Error = null;
        Done = null;
        Summary = string.Empty;
        Counts.Clear();
        Conflicts.Clear();
        CancelCommand.RaiseCanExecuteChanged();
        OnPreviewChanged();
    }

    private void OnPreviewChanged()
    {
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(IsMerge));
        OnPropertyChanged(nameof(IsReplace));
        OnPropertyChanged(nameof(ChangesNothing));
        OnPropertyChanged(nameof(HasConflicts));
        OnPropertyChanged(nameof(HasNamed));
        MergeCommand.RaiseCanExecuteChanged();
        ReplaceCommand.RaiseCanExecuteChanged();
        OnChoiceChanged();
    }

    private void OnChoiceChanged()
    {
        OnPropertyChanged(nameof(ChoicesMissing));
        RestoreCommand.RaiseCanExecuteChanged();
    }
}
