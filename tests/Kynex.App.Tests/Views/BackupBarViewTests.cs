using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>Backup and restore has one main action, Save backup file, in its bottom bar, also during a restore.</summary>
public sealed class BackupBarViewTests : IDisposable
{
    private const string PASSWORD = "correct horse 7";
    private readonly TestWorkspace _workspace = new();
    private readonly TestWorkspace _oldPhone = new();

    public void Dispose()
    {
        _workspace.Dispose();
        _oldPhone.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SaveBackupFileIsTheOnePrimaryInTheBottomBar(double textScale)
    {
        _ = await _oldPhone.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, PASSWORD).ConfigureAwait(true);
        await Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            AssertSaveIsTheOnePrimaryInTheBar(window);

            // The password step of a restore keeps Save backup file as the one primary action.
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ChooseBackupFile"))).ConfigureAwait(true);
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenBackupFile"));
            AssertSaveIsTheOnePrimaryInTheBar(window);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Backup-bar-320x640-" + (textScale * 100).ToString("F0", CultureInfo.InvariantCulture));
        }).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AnExportErrorScrollsIntoViewAfterSave(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            BackupViewModel backup = Assert.IsType<BackupViewModel>(navigator.Current);
            backup.Password = "short";
            backup.PasswordRepeat = "short";
            ScrollViewer scroll = UiTree.All<ScrollViewer>(window).First();
            scroll.ScrollToEnd();
            await UiTree.WaitAsync().ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveBackup"))).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            AssertErrorInView(window, scroll, backup, "The export error is not in view after Save.");

            // The same error a second time, after the user scrolled away again, comes into view too.
            scroll.ScrollToEnd();
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveBackup"))).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            AssertErrorInView(window, scroll, backup, "The export error is not in view after a second Save.");
        });
    }

    [Fact]
    public Task ASecondEqualResultScrollsIntoViewToo()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, 2).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            BackupViewModel backup = Assert.IsType<BackupViewModel>(navigator.Current);
            backup.WithoutPassword = true;
            ScrollViewer scroll = UiTree.All<ScrollViewer>(window).First();
            Button save = UiTree.Find<Button>(window, UiTree.Text("SaveBackup"));
            await UiTree.ClickAsync(save).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string first = Assert.IsType<string>(backup.Status);

            scroll.ScrollToEnd();
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(save).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal(first, backup.Status);
            TextBlock status = UiTree.All<TextBlock>(window).Single(block => string.Equals(block.Text, backup.Status, StringComparison.Ordinal));
            Rect box = new Rect(status.Bounds.Size).TransformToAABB(status.TransformToVisual(scroll)!.Value);
            Assert.True(box.Top >= -0.5 && box.Bottom <= scroll.Viewport.Height + 0.5, "The second result is not in view after Save.");
        });
    }

    private static void AssertErrorInView(Window window, ScrollViewer scroll, BackupViewModel backup, string message)
    {
        TextBlock error = UiTree.All<TextBlock>(window).Single(block => string.Equals(block.Text, backup.InputStatus, StringComparison.Ordinal));
        Rect box = new Rect(error.Bounds.Size).TransformToAABB(error.TransformToVisual(scroll)!.Value);
        Assert.True(box.Top >= -0.5 && box.Bottom <= scroll.Viewport.Height + 0.5, message);
    }

    private static void AssertSaveIsTheOnePrimaryInTheBar(Window window)
    {
        Button save = UiTree.Find<Button>(window, UiTree.Text("SaveBackup"));
        Assert.Contains(save.GetVisualAncestors().OfType<Border>(), static border => border.Classes.Contains("bar"));
        Assert.Same(save, Assert.Single(UiTree.All<Button>(window), static button => button.Classes.Contains("primary")));
    }
}
