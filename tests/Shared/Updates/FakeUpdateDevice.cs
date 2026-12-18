using System;
using System.Collections.Generic;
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

    /// <summary>Gets or sets a gate that holds the inspection until a test opens it.</summary>
    public TaskCompletionSource? HoldInspect { get; set; }

    public TaskCompletionSource InspectStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int LastSession { get; private set; }

    /// <summary>Gets or sets an action that runs after the commit, before the install returns, as an early installer broadcast does.</summary>
    public Action<int>? OnCommitted { get; set; }

    public InstalledApp? ReadInstalled()
    {
        return App;
    }

    public async Task<ApkFacts?> InspectAsync(string path, CancellationToken cancellationToken)
    {
        Inspected.Add(path);
        _ = InspectStarted.TrySetResult();
        if (HoldInspect is { } hold)
        {
            await hold.Task.ConfigureAwait(false);
        }

        return Facts;
    }

    public void OpenInstallSettings()
    {
        SettingsOpened++;
    }

    public Task<bool> InstallAsync(string path, Action<int> committing, CancellationToken cancellationToken)
    {
        if (!InstallStarts)
        {
            return Task.FromResult(false);
        }

        Installed = path;
        LastSession++;
        committing(LastSession);
        OnCommitted?.Invoke(LastSession);
        return Task.FromResult(true);
    }
}
