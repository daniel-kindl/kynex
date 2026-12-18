using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Tests;

internal sealed class FakeUpdateDevice(string apkPath) : IUpdateDevice
{
    public string ApkPath { get; } = apkPath;

    public InstalledApp? App { get; set; } = new(UpdateFixtures.PACKAGE, 200, UpdateFixtures.SIGNER);

    public ApkFacts? Facts { get; set; } = UpdateFixtures.Facts();

    public bool CanRequestInstalls { get; set; } = true;

    public bool InstallStarts { get; set; } = true;

    public int SettingsOpened { get; private set; }

    public string? Installed { get; private set; }

    public List<string> Inspected { get; } = [];

    public InstalledApp? ReadInstalled()
    {
        return App;
    }

    public Task<ApkFacts?> InspectAsync(string path, CancellationToken cancellationToken)
    {
        Inspected.Add(path);
        return Task.FromResult(Facts);
    }

    public void OpenInstallSettings()
    {
        SettingsOpened++;
    }

    public Task<bool> InstallAsync(string path, CancellationToken cancellationToken)
    {
        if (InstallStarts)
        {
            Installed = path;
        }

        return Task.FromResult(InstallStarts);
    }
}
