using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Kynex.App;

/// <summary>
/// The backup file picker on the storage provider of the platform. On Android this is the system document picker, so
/// the user picks the place and the name of each file and Kynex needs no storage permission.
/// </summary>
public sealed class StorageBackupFiles : IBackupFiles
{
    private Visual? _view;

    /// <inheritdoc/>
    public Task<Stream?> CreateAsync(string suggestedName, CancellationToken cancellationToken)
    {
        return SaveAsync(new FilePickerSaveOptions { SuggestedFileName = suggestedName, ShowOverwritePrompt = true });
    }

    /// <inheritdoc/>
    public Task<Stream?> CreateAsync(string suggestedName, string mimeType, CancellationToken cancellationToken)
    {
        return SaveAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(suggestedName) { MimeTypes = [mimeType] }],
        });
    }

    /// <inheritdoc/>
    public async Task<Stream?> OpenAsync(CancellationToken cancellationToken)
    {
        IStorageProvider? storage = Storage();
        if (storage is not { CanOpen: true })
        {
            return null;
        }

        // No type filter: Android does not know the type of a backup file, so a filter hides it.
        IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false }).ConfigureAwait(true);
        return files.Count == 0 ? null : await files[0].OpenReadAsync().ConfigureAwait(true);
    }

    /// <summary>Sets the view whose window has the storage provider. The app sets it when it creates its view.</summary>
    /// <param name="view">The view.</param>
    internal void Attach(Visual view)
    {
        _view = view;
    }

    private async Task<Stream?> SaveAsync(FilePickerSaveOptions options)
    {
        IStorageProvider? storage = Storage();
        if (storage is not { CanSave: true })
        {
            return null;
        }

        IStorageFile? file = await storage.SaveFilePickerAsync(options).ConfigureAwait(true);
        return file is null ? null : await file.OpenWriteAsync().ConfigureAwait(true);
    }

    private IStorageProvider? Storage()
    {
        return _view is null ? null : TopLevel.GetTopLevel(_view)?.StorageProvider;
    }
}
