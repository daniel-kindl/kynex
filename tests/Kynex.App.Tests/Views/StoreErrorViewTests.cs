using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-050, AC-027 and AC-060 in a headless window: the view after a store that does not open tells why, has named
/// actions that meet the target rules, and fits at 320 dp, at 411 dp, in landscape and with the largest font.
/// </summary>
public sealed class StoreErrorViewTests
{
    [Fact]
    public Task AStoreThatDoesNotOpenShowsANamedErrorAndWhatToDo()
    {
        return Ui.RunAsync(() =>
        {
            Window window = Show(new StoreRecovery(StoreProblem.Unknown), UiTree.NARROW, 640, textScale: 1);

            TextBlock title = UiTree.Find<TextBlock>(window, UiTree.Text("StoreErrorTitle"));
            Assert.Equal(1, Avalonia.Automation.AutomationProperties.GetHeadingLevel(title));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("StoreErrorText"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("StoreErrorSafe"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("StoreErrorStep"));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("StoreSaveCopy")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("StoreRetry")));
        });
    }

    [Theory]
    [InlineData(StoreProblem.UpdateFailed, "StoreUpdateFailedText", UiTree.NARROW, 640, 1)]
    [InlineData(StoreProblem.UpdateFailed, "StoreUpdateFailedText", UiTree.NARROW, 640, 2)]
    [InlineData(StoreProblem.UpdateFailed, "StoreUpdateFailedText", UiTree.WIDE, 840, 1)]
    [InlineData(StoreProblem.UpdateFailed, "StoreUpdateFailedText", 840, UiTree.WIDE, 1)]
    [InlineData(StoreProblem.LowStorage, "StoreLowStorageText", UiTree.NARROW, 640, 1)]
    [InlineData(StoreProblem.LowStorage, "StoreLowStorageText", UiTree.NARROW, 640, 2)]
    [InlineData(StoreProblem.NewerData, "StoreNewerDataText", UiTree.NARROW, 640, 1)]
    public Task EachProblemShowsItsTextAndMeetsTheTargetRules(StoreProblem problem, string textKey, double width, double height, double textScale)
    {
        return Ui.RunAsync(() =>
        {
            StoreRecovery recovery = new(problem)
            {
                RecoveryCopyPath = problem == StoreProblem.UpdateFailed ? "/nonexistent/pre-migration.db" : null,
                Retry = static () => { },
            };

            Window window = Show(recovery, width, height, textScale);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text(textKey));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("StoreErrorText")));
            Assert.Equal(problem == StoreProblem.UpdateFailed, UiTree.Has<TextBlock>(window, UiTree.Text("StoreUpdateFailedSafe")));
            Assert.Equal(problem == StoreProblem.UpdateFailed, UiTree.Has<TextBlock>(window, UiTree.Text("StoreUninstallWarning")));
            Assert.Equal(problem != StoreProblem.UpdateFailed, UiTree.Has<TextBlock>(window, UiTree.Text("StoreDataUnchanged")));
            Assert.Equal(problem == StoreProblem.UpdateFailed, UiTree.Has<Button>(window, UiTree.Text("StoreSaveCopy")));
            Assert.Equal(problem != StoreProblem.NewerData, UiTree.Has<Button>(window, UiTree.Text("StoreRetry")));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"StoreError-{problem}-{width}x{height}-{textScale * 100}"));
        });
    }

    private static Window Show(StoreRecovery recovery, double width, double height, double textScale)
    {
        Control view = WorkoutApp.CreateStoreErrorView(recovery);
        App.Theme.TextScale.Apply(view, size => size * textScale);
        Window window = new() { Width = width, Height = height, Content = view };
        window.Show();
        UiTree.Settle();
        return window;
    }
}
