using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class MemoryPreferencesStore : IUpdatePreferencesStore
{
    public UpdatePreferences Preferences { get; set; } = UpdatePreferences.Default;

    public bool FailLoad { get; set; }

    public Task<UpdatePreferences> LoadAsync(CancellationToken cancellationToken)
    {
        return FailLoad ? Task.FromException<UpdatePreferences>(new UpdateStateException("synthetic failure")) : Task.FromResult(Preferences);
    }

    public Task SaveAsync(UpdatePreferences preferences, CancellationToken cancellationToken)
    {
        Preferences = preferences;
        return Task.CompletedTask;
    }
}
