using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R20 to R22 on Settings: check, offer, download with progress and cancel, the handoff and each problem.</summary>
public sealed class UpdateScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task WithoutAnUpdaterSettingsHasNoUpdates()
    {
        _workspace.HasUpdater = false;
        _workspace.Restart();

        SettingsViewModel screen = await OpenAsync();

        Assert.Null(screen.Updates);
        Assert.False(screen.HasUpdates);
    }

    [Fact]
    public async Task BeforeACheckSettingsOffersTheCheckOnly()
    {
        SettingsViewModel screen = await OpenAsync();
        UpdatePanel updates = screen.Updates!;

        Assert.True(screen.HasUpdates);
        Assert.True(updates.ShowsCheck);
        Assert.False(updates.ShowsUpdate);
        Assert.False(updates.ShowsProgress);
        Assert.False(updates.HasStatus);
    }

    [Fact]
    public async Task ACheckWithNothingNewerSaysUpToDate()
    {
        _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.2.0");
        UpdatePanel updates = (await OpenAsync()).Updates!;

        await updates.CheckCommand.ExecuteAsync();

        Assert.Equal("[UpdateUpToDate]", updates.Status);
        Assert.False(updates.StatusIsProblem);
        Assert.True(updates.ShowsCheck);
        Assert.False(updates.ShowsUpdate);
    }

    [Fact]
    public async Task ACheckThatFindsANewerReleaseOffersTheUpdate()
    {
        _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.3.0");
        UpdatePanel updates = (await OpenAsync()).Updates!;

        await updates.CheckCommand.ExecuteAsync();

        Assert.Equal("Kynex 0.3.0 is available.", updates.Status);
        Assert.True(updates.ShowsUpdate);
        Assert.Equal("Update to 0.3.0", updates.UpdateLabel);
        Assert.False(updates.ShowsCheck);
    }

    [Fact]
    public async Task AFailedCheckSaysSo()
    {
        _workspace.Updates.Feed.Fails = true;
        UpdatePanel updates = (await OpenAsync()).Updates!;

        await updates.CheckCommand.ExecuteAsync();

        Assert.Equal("[UpdateCheckFailed]", updates.Status);
        Assert.True(updates.StatusIsProblem);
        Assert.True(updates.ShowsCheck);
    }

    [Fact]
    public async Task UpdateHandsTheApkToTheAndroidInstaller()
    {
        UpdatePanel updates = await OfferAsync();

        await updates.UpdateCommand.ExecuteAsync();

        Assert.Equal(_workspace.Updates.Device.ApkPath, _workspace.Updates.Device.Installed);
        Assert.Equal("[UpdateInstalling]", updates.Status);
        Assert.False(updates.StatusIsProblem);
        Assert.False(updates.ShowsUpdate);
    }

    [Fact]
    public async Task AnOpenWorkoutBlocksTheUpdateAndSaysWhy()
    {
        _ = await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel);
        UpdatePanel updates = await OfferAsync();

        await updates.UpdateCommand.ExecuteAsync();

        Assert.Null(_workspace.Updates.Device.Installed);
        Assert.Equal("[UpdateWorkoutOpen]", updates.Status);
        Assert.True(updates.StatusIsProblem);
        Assert.True(updates.ShowsUpdate);
    }

    [Theory]
    [InlineData(DownloadOutcome.Failed, "[UpdateDownloadFailed]")]
    [InlineData(DownloadOutcome.Mismatch, "[UpdateFileMismatch]")]
    public async Task AFailedDownloadSaysWhy(DownloadOutcome outcome, string status)
    {
        _workspace.Updates.Downloader.Outcome = outcome;
        UpdatePanel updates = await OfferAsync();

        await updates.UpdateCommand.ExecuteAsync();

        Assert.Equal(status, updates.Status);
        Assert.True(updates.StatusIsProblem);
        Assert.True(updates.ShowsUpdate);
    }

    [Fact]
    public async Task AnApkWithAnotherSignerIsRefused()
    {
        _workspace.Updates.Device.Facts = UpdateFixtures.Facts() with { Signers = [new string('c', 64)] };
        UpdatePanel updates = await OfferAsync();

        await updates.UpdateCommand.ExecuteAsync();

        Assert.Equal("[UpdateWrongSigner]", updates.Status);
        Assert.Null(_workspace.Updates.Device.Installed);
    }

    [Fact]
    public async Task WithoutTheInstallPermissionSettingsSaysWhatToDo()
    {
        _workspace.Updates.Device.CanRequestInstalls = false;
        UpdatePanel updates = await OfferAsync();

        await updates.UpdateCommand.ExecuteAsync();

        Assert.Equal(1, _workspace.Updates.Device.SettingsOpened);
        Assert.Equal("[UpdateNeedsPermission]", updates.Status);
    }

    [Fact]
    public async Task TheDownloadShowsItsProgressAndCancelStopsIt()
    {
        _workspace.Updates.Downloader.WaitsForCancel = true;
        _workspace.Updates.Downloader.Progress = 0.42;
        UpdatePanel updates = await OfferAsync();

        Task update = updates.UpdateCommand.ExecuteAsync();
        await _workspace.Updates.Downloader.Started.Task.WaitAsync(TestWorkspace.Cancel);
        updates.Refresh();

        Assert.True(updates.ShowsProgress);
        Assert.Equal(42, updates.Progress);
        Assert.Equal("Downloading 42%", updates.ProgressText);
        Assert.False(updates.ShowsUpdate);
        Assert.False(updates.ShowsCheck);

        await updates.CancelCommand.ExecuteAsync();
        await update.ConfigureAwait(true);

        Assert.False(updates.ShowsProgress);
        Assert.True(updates.ShowsUpdate);
        Assert.Null(_workspace.Updates.Device.Installed);
    }

    [Fact]
    public async Task AnInstallerThatEndsWithoutTheUpdateSaysSo()
    {
        UpdatePanel updates = await OfferAsync();
        await updates.UpdateCommand.ExecuteAsync();

        _workspace.Services.Updates!.OnInstallerFinished(_workspace.Updates.Device.LastSession, cancelled: true);
        updates.Refresh();

        Assert.Equal("[UpdateInstallCancelled]", updates.Status);
        Assert.True(updates.ShowsUpdate);
    }

    [Fact]
    public async Task TheSettingsTabShowsADotWhileAnUpdateIsOffered()
    {
        _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.3.0");
        ShellViewModel shell = new(_navigator, _workspace.Services.Updates);
        await _navigator.StartAsync(_workspace.Context(_navigator));

        Assert.False(shell.HasUpdate);

        await _workspace.Services.Updates!.CheckAtLaunchAsync(TestWorkspace.Cancel);
        shell.Tick();

        Assert.True(shell.HasUpdate);
    }

    private async Task<UpdatePanel> OfferAsync()
    {
        _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.3.0");
        UpdatePanel updates = (await OpenAsync().ConfigureAwait(true)).Updates!;
        await updates.CheckCommand.ExecuteAsync().ConfigureAwait(true);
        return updates;
    }

    private async Task<SettingsViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(true);
        await TestWorkspace.ShowSettingsTabAsync(_navigator).ConfigureAwait(true);
        return Assert.IsType<SettingsViewModel>(_navigator.Current);
    }
}
