using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-034, AC-035 and AC-041 in a headless window: the backup screen, the password step, the preview with a choice, the
/// question before a replace and a failure meet the target rules, have names and headings, and fit at the narrowest
/// width, in landscape and with the largest font.
/// </summary>
public sealed class BackupViewTests : IDisposable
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
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheBackupScreenMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator _) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenBackup"))).ConfigureAwait(true);

            Assert.Equal(1, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("BackupTitle"))));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("BackupExportTitle"))));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("RestoreTitle"))));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("SystemBackupTitle"))));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("SystemBackupLimit"));
            _ = UiTree.Find<CheckBox>(window, UiTree.Text("BackupWithoutPassword"));
            Assert.Equal(2, UiTree.All<TextBox>(window).Count(static box => !string.IsNullOrEmpty(AutomationProperties.GetName(box))));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Backup-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheChoiceWithoutAPasswordShowsItsWarning(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.IsType<BackupViewModel>(navigator.Current).WithoutPassword = true;
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("BackupWithoutPasswordHint"));
            Assert.Empty(UiTree.All<TextBox>(window));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Backup-without-password-" + Size(width, height, textScale));
        });
    }

    [Fact]
    public Task AShortPasswordShowsItsErrorWithTheWarningIcon()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            BackupViewModel backup = Assert.IsType<BackupViewModel>(navigator.Current);
            backup.Password = "short";
            backup.PasswordRepeat = "short";
            await backup.ExportAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            TextBlock error = UiTree.All<TextBlock>(window).Single(block => string.Equals(block.Text, backup.InputStatus, StringComparison.Ordinal));
            Grid row = Assert.IsType<Grid>(error.Parent);
            Assert.True(row.IsEffectivelyVisible);
            _ = Assert.Single(row.Children.OfType<Avalonia.Controls.Shapes.Path>());
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task ThePasswordStepAndAWrongPasswordMeetTheRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _oldPhone.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, PASSWORD).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ChooseBackupFile"))).ConfigureAwait(true);
            Assert.IsType<BackupViewModel>(navigator.Current).Restore.Password = "correct horse 8";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenBackupFile"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("BackupWrongPassword"));
            _ = UiTree.Find<TextBox>(window, UiTree.Text("LabelRestorePassword"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Find<Button>(window, UiTree.Text("OpenBackupFile")).BringIntoView();
            await UiTree.WaitAsync().ConfigureAwait(true);
            UiTree.Capture(window, "Restore-password-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task ThePreviewWithAChoiceMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Guid workout = await _oldPhone.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            RestorePanel restore = Assert.IsType<BackupViewModel>(navigator.Current).Restore;
            await restore.ChooseCommand.ExecuteAsync().ConfigureAwait(true);
            await restore.RestoreCommand.ExecuteAsync().ConfigureAwait(true);
            _ = await _workspace.Services.Sessions.Corrections.ReplaceNotesAsync(workout, "Changed here", TestWorkspace.Cancel).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ChooseBackupFile"))).ConfigureAwait(true);

            ConflictItem conflict = Assert.Single(restore.Conflicts);
            _ = UiTree.Find<RadioButton>(window, conflict.KeepBothName);
            _ = UiTree.Find<RadioButton>(window, UiTree.Text("RestoreMerge"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RestoreChoicesMissing"));
            Assert.Equal(3, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("RestoreConflictsTitle"))));
            Assert.False(UiTree.Find<Button>(window, UiTree.Text("RestoreRun")).IsEffectivelyEnabled);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.All<ScrollViewer>(window).First().ScrollToEnd();
            UiTree.Capture(window, "Restore-preview-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task ThePreviewNamesTheRecordsAndMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _oldPhone.Services.Routines.CreateAsync(Guid.NewGuid(), "Upper body strength", TestWorkspace.Cancel).ConfigureAwait(true);
            _ = await _workspace.Services.Routines.CreateAsync(Guid.NewGuid(), "Legs", TestWorkspace.Cancel).ConfigureAwait(true);
            _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            RestorePanel restore = Assert.IsType<BackupViewModel>(navigator.Current).Restore;
            await restore.ChooseCommand.ExecuteAsync().ConfigureAwait(true);
            await restore.ReplaceCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal(4, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("RestoreNamedTitle"))));
            _ = UiTree.Find<TextBlock>(window, "Routine: Upper body strength");
            _ = UiTree.Find<TextBlock>(window, "Routine: Legs");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Find<TextBlock>(window, "Routine: Legs").BringIntoView();
            UiTree.Capture(window, "Restore-named-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheQuestionBeforeAReplaceMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _oldPhone.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowBackupAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            BackupViewModel screen = Assert.IsType<BackupViewModel>(navigator.Current);
            await screen.Restore.ChooseCommand.ExecuteAsync().ConfigureAwait(true);
            await screen.Restore.ReplaceCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("RestoreRun"))).ConfigureAwait(true);

            Assert.Equal(1, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("RestoreReplaceTitle"))));
            _ = UiTree.Find<Button>(window, UiTree.Text("RestoreConfirmReplace"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("BackupTitle")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Restore-replace-" + Size(width, height, textScale));
        });
    }

    private static string Size(double width, double height, double textScale)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
    }
}
