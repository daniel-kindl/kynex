using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class MemoryPreferencesStore : IUpdatePreferencesStore
{
    public UpdatePreferences Preferences { get; set; } = UpdatePreferences.Default;

    private readonly TaskCompletionSource _loadRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _saveRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _holdLoad;
    private int _holdSave;

    public bool FailLoad { get; set; }

    public int Loads { get; private set; }

    /// <summary>Holds the next load until <see cref="ReleaseLoad"/>. The load returns the value at the call, as a read before a later write.</summary>
    public void HoldNextLoad()
    {
        _holdLoad = 1;
    }

    public void ReleaseLoad()
    {
        _ = _loadRelease.TrySetResult();
    }

    /// <summary>Holds the next save until <see cref="ReleaseSave"/>. The save writes its value at the release.</summary>
    public void HoldNextSave()
    {
        _holdSave = 1;
    }

    public void ReleaseSave()
    {
        _ = _saveRelease.TrySetResult();
    }

    public async Task<UpdatePreferences> LoadAsync(CancellationToken cancellationToken)
    {
        Loads++;
        if (FailLoad)
        {
            throw new UpdateStateException("synthetic failure");
        }

        UpdatePreferences read = Preferences;
        if (Interlocked.Exchange(ref _holdLoad, 0) == 1)
        {
            await _loadRelease.Task.ConfigureAwait(false);
        }

        return read;
    }

    public async Task SaveAsync(UpdatePreferences preferences, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _holdSave, 0) == 1)
        {
            await _saveRelease.Task.ConfigureAwait(false);
        }

        Preferences = preferences;
    }
}
