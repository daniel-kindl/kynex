using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// AC-060: the text follows the largest OS font setting, and no critical content is clipped. Avalonia does not apply
/// the Android font scale, so the app scales its font tokens.
/// </summary>
public sealed partial class TextScaleTests : IDisposable
{
    private static readonly string[] s_tabs = ["TabHome", "TabWorkouts", "TabProgress", "TabHistory"];
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public void EachFontSizeUsesADynamicToken()
    {
        string[] found = [.. Directory.EnumerateFiles(RepositoryFiles.AppSource, "*.axaml", SearchOption.AllDirectories)
            .SelectMany(file => StaticFontSize.Matches(File.ReadAllText(file)).Select(match => $"{Path.GetFileName(file)}: {match.Value}"))];

        Assert.Empty(found);
    }

    [Fact]
    public Task At200PercentTheActiveWorkoutKeepsItsTargetsAndCompleteSetInTheWindow()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: 2).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            TextBlock title = UiTree.All<TextBlock>(window).First(block => string.Equals(block.Text, "Back squat", StringComparison.Ordinal));
            Assert.Equal(56, title.FontSize);
            Assert.Empty(TargetAudit.Run(window));
            Button complete = UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
            Point? origin = complete.TranslatePoint(new Point(0, 0), window);
            _ = Assert.NotNull(origin);
            Assert.True(origin.Value.Y + complete.Bounds.Height <= window.Bounds.Height, "Complete set is below the window.");
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-320-text200");
        });
    }

    [Fact]
    public Task At200PercentEachNavigationLabelFitsItsItem()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, textScale: 2).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            foreach (string key in s_tabs)
            {
                TabStripItem item = UiTree.Find<TabStripItem>(window, UiTree.Text(key));
                TextBlock label = UiTree.All<TextBlock>(item).Single();
                Point? left = label.TranslatePoint(new Point(0, 0), item);
                Point? right = label.TranslatePoint(new Point(label.TextLayout.WidthIncludingTrailingWhitespace, 0), item);
                Assert.True(left?.X >= 0 && right?.X <= item.Bounds.Width, $"{label.Text} does not fit its item.");
            }

            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Home-320-text200");
        });
    }

    [Fact]
    public Task At200PercentTheNavigationLabelsHaveOneSize()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, textScale: 2).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            double[] heights = [.. s_tabs.Select(key =>
            {
                TabStripItem item = UiTree.Find<TabStripItem>(window, UiTree.Text(key));
                TextBlock label = UiTree.All<TextBlock>(item).Single();
                Point top = label.TranslatePoint(new Point(0, 0), window) ?? throw new InvalidOperationException("The label has no position.");
                Point bottom = label.TranslatePoint(new Point(0, label.Bounds.Height), window) ?? throw new InvalidOperationException("The label has no position.");
                return bottom.Y - top.Y;
            })];

            Assert.True(heights.Max() - heights.Min() < 0.5, "The navigation labels have the heights " + string.Join(", ", heights.Select(height => height.ToString("F1", CultureInfo.InvariantCulture))) + ".");
        });
    }

    [Fact]
    public Task TheWorkoutAppAppliesTheTextScaleToItsView()
    {
        return Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            app.SetTextScale(static size => size * 1.5);
            await app.StartAsync().ConfigureAwait(true);
            Window window = new() { Width = UiTree.NARROW, Height = 640, Content = app.CreateView() };
            window.Show();
            await UiTree.WaitAsync().ConfigureAwait(true);

            TextBlock title = UiTree.All<TextBlock>(window).First(block => string.Equals(block.Text, UiTree.Text("HomeTitle"), StringComparison.Ordinal));
            Assert.Equal(42, title.FontSize);

            app.SetTextScale(static size => size);
            UiTree.Settle();
            Assert.Equal(28, title.FontSize);
        });
    }

    [GeneratedRegex("""FontSize(?:"\s+Value)?="\{StaticResource""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex StaticFontSize { get; }
}
