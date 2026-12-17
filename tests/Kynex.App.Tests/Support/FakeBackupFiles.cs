using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.App.Tests.Support;

/// <summary>A file picker that keeps the saved file in memory and gives a set file to open.</summary>
internal sealed class FakeBackupFiles : IBackupFiles
{
    private byte[]? _saved;

    /// <summary>Gets or sets a value indicating whether the user cancels the picker.</summary>
    public bool Cancels { get; set; }

    /// <summary>Gets or sets the file that the user picks, or null for a cancel.</summary>
    public byte[]? NextFile { get; set; }

    /// <summary>Gets the name that the save picker suggested.</summary>
    public string? SuggestedName { get; private set; }

    /// <summary>Gets the MIME type that the save picker got, or null.</summary>
    public string? MimeType { get; private set; }

    /// <summary>Gets the bytes of the last saved file after the screen closed it.</summary>
    public byte[] Saved => _saved ?? [];

    /// <summary>Gets a value indicating whether a file was saved.</summary>
    public bool HasSaved => _saved is not null;

    public Task<Stream?> CreateAsync(string suggestedName, CancellationToken cancellationToken)
    {
        if (Cancels)
        {
            return Task.FromResult<Stream?>(null);
        }

        SuggestedName = suggestedName;
        return Task.FromResult<Stream?>(new SavedFile(this));
    }

    public Task<Stream?> CreateAsync(string suggestedName, string mimeType, CancellationToken cancellationToken)
    {
        MimeType = mimeType;
        return CreateAsync(suggestedName, cancellationToken);
    }

    public Task<Stream?> OpenAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<Stream?>(NextFile is null || Cancels ? null : new MemoryStream(NextFile));
    }

    /// <summary>A file that keeps its bytes in the picker when the screen closes it.</summary>
    /// <param name="owner">The picker.</param>
    private sealed class SavedFile(FakeBackupFiles owner) : MemoryStream
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                owner._saved = ToArray();
            }

            base.Dispose(disposing);
        }
    }
}
