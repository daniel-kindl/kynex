using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// Settings › Training: each timer is one row with its name and an inline stepper, and the timer alerts are one row of
/// three equal choices. With large text the parts stack, and nothing is cut off.
/// </summary>
public sealed class SettingsTrainingLayoutTests : IDisposable
{
    private static readonly string[] AlertKeys = ["TimerAlertSoundAndVibration", "TimerAlertVibration", "TimerAlertOff"];

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(360)]
    [InlineData(UiTree.WIDE)]
    public Task EachTimerIsOneRowAndTheAlertsAreThreeEqualChoices(double width)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, width, 900).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            AssertOneRow(window, UiTree.Find<TextBlock>(window, UiTree.Text("SettingsRestTimer")), UiTree.Find<Button>(window, UiTree.Text("SubtractRest")), UiTree.Find<Button>(window, UiTree.Text("AddRest")));
            AssertOneRow(window, UiTree.Find<TextBlock>(window, UiTree.Text("SettingsLeadIn")), UiTree.Find<Button>(window, UiTree.Text("DecreaseLeadIn")), UiTree.Find<Button>(window, UiTree.Text("IncreaseLeadIn")));
            Rect[] choices = [.. AlertKeys.Select(key => Box(UiTree.Find<ToggleButton>(window, UiTree.Text(key)), window))];
            Assert.All(choices, box => Assert.True(Math.Abs(box.Center.Y - choices[0].Center.Y) < 1, "The alert choices are not on one row."));
            Assert.All(choices, box => Assert.True(Math.Abs(box.Width - choices[0].Width) < 1, "The alert choices are not equal."));
            Assert.DoesNotContain(UiTree.All<TextBlock>(window), static block => block.Text?.StartsWith("How Kynex tells you", StringComparison.Ordinal) == true);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Settings-training-" + width.ToString(System.Globalization.CultureInfo.InvariantCulture));
        });
    }

    [Fact]
    public Task WithTheLargestTextNothingIsCutOff()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, 2).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);

            _ = UiTree.Find<ToggleButton>(window, UiTree.Text("TimerAlertOff"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    private static void AssertOneRow(Window window, TextBlock label, params Control[] controls)
    {
        Rect labelBox = Box(label, window);
        foreach (Control control in controls)
        {
            Rect box = Box(control, window);
            Assert.True(labelBox.Center.Y >= box.Top && labelBox.Center.Y <= box.Bottom, "The name is not on the row of its stepper.");
            Assert.True(box.Left >= labelBox.Right - 0.5, "A stepper is not right of its name.");
        }
    }

    private static Rect Box(Control control, Visual root)
    {
        return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(root)!.Value);
    }
}
