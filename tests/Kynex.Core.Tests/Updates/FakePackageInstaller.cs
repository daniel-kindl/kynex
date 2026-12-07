using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>Records the handoffs to the installer.</summary>
internal sealed class FakePackageInstaller : IPackageInstallerAccess
{
    public bool CanRequestInstalls { get; set; } = true;

    public bool Accepts { get; set; } = true;

    public int Handoffs { get; private set; }

    public int SettingsOpened { get; private set; }

    public Action? OnHandoff { get; set; }

    public void OpenInstallSettings()
    {
        SettingsOpened++;
    }

    public Task<bool> InstallPendingAsync(CancellationToken cancellationToken)
    {
        Handoffs++;
        OnHandoff?.Invoke();
        return Task.FromResult(Accepts);
    }
}
