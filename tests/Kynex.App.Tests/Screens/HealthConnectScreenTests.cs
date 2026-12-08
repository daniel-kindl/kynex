using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.HealthSync;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-033, AC-059 and HC-001 step 5: Home shows the Health Connect state with text, a tone and one action, and the state
/// changes with no user input when a sync ends. History shows the sessions of other apps with their origin and no action.
/// The privacy screen shows how Kynex uses Health Connect.
/// </summary>
public sealed class HealthConnectScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task HomeHasNoHealthConnectLineWhenTheHostHasNoSync()
    {
        HomeViewModel home = await HomeAsync();

        Assert.False(home.HealthConnect.IsShown);
    }

    [Theory]
    [InlineData(HealthExportState.Checking, "[HealthChecking]", (int)HealthTone.Neutral, null)]
    [InlineData(HealthExportState.Unavailable, "[HealthUnavailable]", (int)HealthTone.Neutral, null)]
    [InlineData(HealthExportState.Off, "[HealthOff]", (int)HealthTone.Neutral, "[HealthConnectAction]")]
    [InlineData(HealthExportState.PermissionNeeded, "[HealthPermissionNeeded]", (int)HealthTone.Attention, "[HealthAllowAction]")]
    [InlineData(HealthExportState.Waiting, "[HealthWaiting]", (int)HealthTone.Neutral, null)]
    [InlineData(HealthExportState.Retrying, "[HealthRetrying]", (int)HealthTone.Attention, "[HealthRetryAction]")]
    [InlineData(HealthExportState.Failed, "[HealthFailed]", (int)HealthTone.Attention, "[HealthRetryAction]")]
    [InlineData(HealthExportState.UpToDate, "[HealthUpToDate]", (int)HealthTone.Good, null)]
    public async Task EachExportStateHasItsTextToneAndAction(HealthExportState state, string text, int tone, string? action)
    {
        HealthConnectPanel panel = (await HomeAsync(withHealthConnect: true)).HealthConnect;

        panel.Show(Status(state) with { Import = HealthImportState.UpToDate });

        Assert.Equal(text, panel.Text);
        Assert.Equal((HealthTone)tone, panel.Tone);
        Assert.Equal(action is not null, panel.HasAction);
        Assert.Equal(action ?? string.Empty, panel.ActionText);
        Assert.Equal(action is not null, panel.ActionCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task StaleImportedSessionsAskForAccessAndSayThatTheyCanBeOutOfDate()
    {
        HealthConnectPanel panel = (await HomeAsync(withHealthConnect: true)).HealthConnect;

        panel.Show(Status(HealthExportState.UpToDate) with { Import = HealthImportState.Stale, HistoryLimited = true });

        Assert.Equal(HealthTone.Attention, panel.Tone);
        Assert.Equal("[HealthAllowAction]", panel.ActionText);
        Assert.Equal("[HealthImportStale] [HealthHistoryLimited]", panel.Detail);
    }

    [Fact]
    public async Task AFailedImportReadOffersRetryWithItsNextAttemptTime()
    {
        HealthConnectPanel panel = (await HomeAsync(withHealthConnect: true)).HealthConnect;

        panel.Show(Status(HealthExportState.UpToDate) with { Import = HealthImportState.Retrying, NextAttemptAt = TestWorkspace.T0.AddMinutes(5) });

        Assert.Equal("[HealthRetryAction]", panel.ActionText);
        Assert.Equal("[HealthImportRetrying]", panel.Detail);
    }

    [Fact]
    public async Task TheStatusOnHomeChangesWhenASyncEndsWithNoUserInput()
    {
        HealthConnectKit kit = new(_workspace);
        kit.Platform.Granted = HealthPermissions.None;
        HomeViewModel home = await HomeAsync();
        Assert.Equal("[HealthChecking]", home.HealthConnect.Text);

        kit.Sync.RequestSync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal("[HealthOff]", home.HealthConnect.Text);
    }

    [Fact]
    public async Task ConnectAsksForThePermissionsAndThenSyncs()
    {
        HealthConnectKit kit = new(_workspace);
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        kit.Platform.Granted = HealthPermissions.None;
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();

        await home.HealthConnect.ActionCommand.ExecuteAsync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal(1, kit.Access.Requests);
        Assert.Equal(0, kit.Access.SettingsOpened);
        Assert.Equal("[HealthUpToDate]", home.HealthConnect.Text);
        _ = Assert.Single(kit.Platform.Owned.Keys, static key => key.Kind == HealthRecordKind.ExerciseSession);
    }

    [Fact]
    public async Task ConnectOpensTheHealthConnectSettingsWhenAndroidShowsNoRequest()
    {
        HealthConnectKit kit = new(_workspace);
        kit.Platform.Granted = HealthPermissions.None;
        kit.Access.Prompts = false;
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();
        Assert.Equal("[HealthConnectAction]", home.HealthConnect.ActionText);

        await home.HealthConnect.ActionCommand.ExecuteAsync();

        Assert.Equal(1, kit.Access.Requests);
        Assert.Equal(1, kit.Access.SettingsOpened);
        Assert.DoesNotContain("[HealthAccessHint]", home.HealthConnect.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenNoScreenOpensTheLineSaysWhereToAllowTheAccessUntilTheAccessIsAllowed()
    {
        HealthConnectKit kit = new(_workspace);
        kit.Platform.Granted = HealthPermissions.None;
        kit.Access.Prompts = false;
        kit.Access.OpensSettings = false;
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();

        await home.HealthConnect.ActionCommand.ExecuteAsync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal(1, kit.Access.SettingsOpened);
        Assert.Contains("[HealthAccessHint]", home.HealthConnect.Detail, StringComparison.Ordinal);
        Assert.Equal("[HealthConnectAction]", home.HealthConnect.ActionText);

        kit.Platform.Granted = HealthPermissions.All;
        kit.Sync.RequestSync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal("[HealthUpToDate]", home.HealthConnect.Text);
        Assert.DoesNotContain("[HealthAccessHint]", home.HealthConnect.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllowAccessOpensTheHealthConnectSettingsWhenAndroidShowsNoRequest()
    {
        HealthConnectKit kit = new(_workspace);
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _ = await kit.RunAsync();
        kit.Platform.Granted = HealthPermissions.ExerciseRead;
        kit.Access.Prompts = false;
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();
        Assert.Equal("[HealthAllowAction]", home.HealthConnect.ActionText);

        await home.HealthConnect.ActionCommand.ExecuteAsync();

        Assert.Equal(1, kit.Access.SettingsOpened);
    }

    [Fact]
    public async Task ARequestThatTheUserDeniesOpensNoOtherScreenAndKeepsTheAction()
    {
        HealthConnectKit kit = new(_workspace);
        kit.Platform.Granted = HealthPermissions.None;
        kit.Access.Answer = HealthPermissions.None;
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();

        await home.HealthConnect.ActionCommand.ExecuteAsync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal(1, kit.Access.Requests);
        Assert.Equal(0, kit.Access.SettingsOpened);
        Assert.Equal("[HealthOff]", home.HealthConnect.Text);
        Assert.Equal("[HealthConnectAction]", home.HealthConnect.ActionText);
    }

    [Fact]
    public async Task ARequestWithNoRationaleOpensNoOtherScreenAndSaysWhereToAllowTheAccess()
    {
        // Issue #72: the user closed the request, or Android showed none for a permission that Kynex has no record of. Kynex
        // cannot tell which, so it opens nothing and the line says where to allow the access (AC-059).
        HealthConnectKit kit = new(_workspace);
        kit.Platform.Granted = HealthPermissions.None;
        kit.Access.Answer = HealthPermissions.None;
        kit.Access.NoRationale = true;
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();

        await home.HealthConnect.ActionCommand.ExecuteAsync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal(1, kit.Access.Requests);
        Assert.Equal(0, kit.Access.SettingsOpened);
        Assert.Equal("[HealthOff]", home.HealthConnect.Text);
        Assert.Equal("[HealthConnectAction]", home.HealthConnect.ActionText);
        Assert.Contains("[HealthAccessHint]", home.HealthConnect.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RetryTriesAgainBeforeTheNextAttemptTime()
    {
        HealthConnectKit kit = new(_workspace);
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        kit.Platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        _ = await kit.RunAsync();
        HomeViewModel home = await HomeAsync();
        Assert.Equal("[HealthRetrying]", home.HealthConnect.Text);

        await home.HealthConnect.ActionCommand.ExecuteAsync();
        await kit.Sync.WhenIdleAsync();
        home.Tick();

        Assert.Equal("[HealthUpToDate]", home.HealthConnect.Text);
    }

    [Fact]
    public async Task ThePrivacyScreenOpensFromHomeAndBackReturns()
    {
        _ = new HealthConnectKit(_workspace);
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);

        await home.HealthConnect.PrivacyCommand.ExecuteAsync();
        HealthPrivacyViewModel privacy = Assert.IsType<HealthPrivacyViewModel>(navigator.Current);
        Assert.False(privacy.IsTopLevel);
        await privacy.BackCommand.ExecuteAsync();

        _ = Assert.IsType<HomeViewModel>(navigator.Current);
    }

    [Fact]
    public async Task HistoryShowsTheSessionsOfOtherAppsInTheirLocalDateWithTheirOrigin()
    {
        HealthConnectKit kit = new(_workspace);
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        DateTimeOffset evening = new(2026, 12, 4, 22, 30, 0, TimeSpan.FromHours(-5));
        kit.Platform.Write(FakeHealthPlatform.Session("com.example.runner", "r-1", TestWorkspace.T0, TimeSpan.FromMinutes(30)) with { AppLabel = "Runner" });
        kit.Platform.Write(FakeHealthPlatform.Session("com.example.watch", "w-1", TestWorkspace.T0, TimeSpan.FromMinutes(30)) with { AppLabel = null });
        kit.Platform.Write(FakeHealthPlatform.Session("com.example.runner", "r-2", evening, TimeSpan.FromMinutes(45)) with { AppLabel = "Runner", ExerciseType = HealthExerciseType.Walking });
        _ = await kit.RunAsync();

        HistoryViewModel history = await HistoryAsync();

        // 22:30 at -05:00 is 03:30 UTC on 5 December, but the session shows on its local date, 4 December.
        Assert.Equal(
            [new DateOnly(2026, 12, 5).ToString("D", CultureInfo.GetCultureInfo("en-US")), new DateOnly(2026, 12, 4).ToString("D", CultureInfo.GetCultureInfo("en-US"))],
            history.Days().Select(static day => day.Heading),
            StringComparer.Ordinal);
        HistoryDayRows today = history.Days()[0];
        _ = Assert.Single(today.Workouts);
        Assert.Equal(["[HistoryImportedFrom Runner]", "[HistoryImportedFromUnknown]"], today.Imported.Select(static item => item.Source).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        ImportedHistoryItem walk = Assert.Single(history.Days()[1].Imported);
        Assert.Equal("[HealthTypeWalking]", walk.Kind);
        Assert.Contains("22:30", walk.Times, StringComparison.Ordinal);
        Assert.Contains("Runner", walk.AccessibleName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HistoryWithNoHealthConnectShowsOnlyKynexWorkouts()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);

        HistoryViewModel history = await HistoryAsync();

        Assert.Empty(Assert.Single(history.Days()).Imported);
    }

    private static HealthSyncStatus Status(HealthExportState state)
    {
        return new HealthSyncStatus(state, HealthPermissions.All, Pending: 0, Failed: 0, NextAttemptAt: TestWorkspace.T0.AddMinutes(1), HealthFailure.None, IsRunning: false);
    }

    private async Task<HomeViewModel> HomeAsync(bool withHealthConnect = false)
    {
        if (withHealthConnect)
        {
            _ = new HealthConnectKit(_workspace);
        }

        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator, new KeyText())).ConfigureAwait(false);
        return Assert.IsType<HomeViewModel>(navigator.Current);
    }

    private async Task<HistoryViewModel> HistoryAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator, new KeyText())).ConfigureAwait(false);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        return Assert.IsType<HistoryViewModel>(navigator.Current);
    }

    /// <summary>Gives each key with its values, so a test sees which text the screen chose.</summary>
    private sealed class KeyText : ITextSource
    {
        public string Get(string key)
        {
            return key switch
            {
                TextKey.TIME_RANGE => "{0} to {1}",
                TextKey.HISTORY_IMPORTED_FROM => "[HistoryImportedFrom {0}]",
                TextKey.HISTORY_IMPORTED_ROW => "[HistoryImportedRow {0}|{1}|{2}|{3}|{4}]",
                _ => "[" + key + "]",
            };
        }

        public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? text)
        {
            text = Get(key);
            return true;
        }
    }
}
