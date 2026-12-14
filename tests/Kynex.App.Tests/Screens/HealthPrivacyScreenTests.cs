using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// Issue #71: Health Connect opens the privacy screen of Kynex from its permission request. The app then shows only that
/// screen, and Back reports that the user left it, so the host closes and Health Connect shows again.
/// </summary>
public sealed class HealthPrivacyScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task HealthConnectOpensOnlyThePrivacyScreenAndEachBackLeavesIt()
    {
        Navigator navigator = new();
        int left = 0;
        navigator.Left += (_, _) => left++;
        await navigator.StartHealthPrivacyAsync(_workspace.Context(navigator));
        HealthPrivacyViewModel privacy = Assert.IsType<HealthPrivacyViewModel>(navigator.Current);

        // Issue #71: no Home shows under the privacy screen, so Back closes the host and Health Connect shows again.
        Assert.True(navigator.CanGoBack);
        await privacy.BackCommand.ExecuteAsync();
        Assert.Equal(1, left);
        Assert.True(await navigator.GoBackAsync());
        Assert.Equal(2, left);
        Assert.Same(privacy, navigator.Current);
    }

    [Fact]
    public Task TheAppReportsThatTheUserLeftThePrivacyScreenThatHealthConnectOpened()
    {
        // The screen shows the Health Connect state in app text, so it starts on the UI thread like the app.
        return Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            int left = 0;
            app.Left += (_, _) => left++;
            await app.StartHealthPrivacyAsync().ConfigureAwait(true);

            Assert.True(await app.GoBackAsync().ConfigureAwait(true));

            Assert.Equal(1, left);
        });
    }

    [Fact]
    public async Task BackOnHomeLeavesTheAppWithNoLeftEvent()
    {
        Navigator navigator = new();
        int left = 0;
        navigator.Left += (_, _) => left++;
        await navigator.StartAsync(_workspace.Context(navigator));

        // Android leaves the app from Home. Only the privacy screen of Health Connect closes its host with the event.
        Assert.False(navigator.CanGoBack);
        Assert.False(await navigator.GoBackAsync());

        Assert.Equal(0, left);
    }
}
