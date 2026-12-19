using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R20 to R22 in the view: the Updates group of Settings and the dot on the Settings tab, at the narrowest width and the largest font.</summary>
public sealed class UpdateViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task SettingsOffersTheCheckAndSaysWhenKynexIsUpToDate(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.2.0");
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsUpdatesTitle"));
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("UpdateCheck"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("UpdateUpToDate"));
            Assert.False(UpdateDot(window).IsEffectivelyVisible);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Update-current-320x640-{textScale * 100:F0}"));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AnOfferShowsTheUpdateButtonAndTheDotOnTheSettingsTab(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.3.0");
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await _workspace.Services.Updates!.CheckAtLaunchAsync(TestWorkspace.Cancel).ConfigureAwait(true);
            Assert.IsType<ShellViewModel>(Assert.IsType<ShellView>(window.Content).DataContext).Tick();
            UiTree.Settle();

            Assert.True(UpdateDot(window).IsEffectivelyVisible);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            TextBlock status = UiTree.Find<TextBlock>(window, UiTree.Text("UpdateAvailable").Replace("{0}", "0.3.0", StringComparison.Ordinal));
            TextBlock heading = UiTree.Find<TextBlock>(window, UiTree.Text("SettingsUpdatesTitle"));
            Assert.Equal(heading.TranslatePoint(default, window)!.Value.X, status.TranslatePoint(default, window)!.Value.X, 0.5);
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateTo").Replace("{0}", "0.3.0", StringComparison.Ordinal));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("UpdateCheck")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Update-available-320x640-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task TheDownloadShowsAProgressBarAndCancel()
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.3.0");
            _workspace.Updates.Downloader.WaitsForCancel = true;
            _workspace.Updates.Downloader.Progress = 0.5;
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("UpdateCheck"))).ConfigureAwait(true);

            Task update = Assert.IsType<SettingsViewModel>(navigator.Current).Updates!.UpdateCommand.ExecuteAsync();
            await _workspace.Updates.Downloader.Started.Task.WaitAsync(TestWorkspace.Cancel).ConfigureAwait(true);
            navigator.Current.Tick();
            UiTree.Settle();

            ProgressBar bar = UiTree.All<ProgressBar>(window).Single();
            Assert.Equal(50, bar.Value);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("UpdateDownloading").Replace("{0}", "50", StringComparison.Ordinal));
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Update-downloading-320x640-100");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("UpdateCancel"))).ConfigureAwait(true);
            await update.ConfigureAwait(true);
            UiTree.Settle();
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateTo").Replace("{0}", "0.3.0", StringComparison.Ordinal));
        });
    }

    private static Ellipse UpdateDot(Window window)
    {
        return window.GetVisualDescendants().OfType<Ellipse>().Single(static dot => string.Equals(dot.Name, "UpdateDot", StringComparison.Ordinal));
    }
}
