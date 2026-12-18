using System;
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

            foreach ((string label, string icon) in new[] { ("DetailStart", "IconStart"), ("DetailEnd", "IconEnd"), ("DetailPaused", "IconPausedTime"), ("DetailExercises", "IconWorkouts"), ("DetailSets", "IconSets"), ("DurationLabel", "IconTimer") })
            {
                string text = UiTree.Text(label);
                Assert.DoesNotContain(UiTree.All<TextBlock>(window), block => string.Equals(block.Text, text, StringComparison.Ordinal));
                Assert.True(UiTree.HasLabeled(window, text), label);
                Assert.True(UiTree.HasIcon(window, icon), icon);
            }

            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Detail-icons");
        });
    }
}
