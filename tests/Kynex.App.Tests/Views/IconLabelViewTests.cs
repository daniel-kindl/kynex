using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// In a headless window: where an icon replaces a label, the label is not shown as text and stays in the
/// accessible name of the value.
/// </summary>
public sealed class IconLabelViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TheDetailOverviewShowsAnIconForEachLabelAndKeepsTheLabelAsTheName()
    {
        return Ui.RunAsync(async () =>
        {
            Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowDetailAsync(sessionId).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("DurationLabel") + " " + detail.DurationText);
            Assert.True(UiTree.HasIcon(window, "IconTimer"));
            Assert.Equal(["IconStart", "IconEnd", "IconPausedTime", "IconWorkouts", "IconSets"], detail.Overview.Select(static line => line.IconKey), StringComparer.Ordinal);
            foreach (DetailLine line in detail.Overview)
            {
                Assert.DoesNotContain(UiTree.All<TextBlock>(window), block => string.Equals(block.Text, line.Label, StringComparison.Ordinal));
                _ = UiTree.Find<TextBlock>(window, line.Label + " " + line.Value);
                Assert.True(UiTree.HasIcon(window, line.IconKey!), line.IconKey);
            }

            Assert.DoesNotContain(UiTree.All<TextBlock>(window), block => string.Equals(block.Text, UiTree.Text("DurationLabel"), StringComparison.Ordinal));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Detail-icons");
        });
    }
}
