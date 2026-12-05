using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kynex.App.Formatting;
using Kynex.App.Screens;
using Kynex.App.Text;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Shows the app in a headless window and finds controls by role and accessible name.</summary>
internal static class UiTree
{
    /// <summary>The narrowest supported phone width in dp (AC-060).</summary>
    public const double NARROW = 320;

    /// <summary>The width of the reference device (Pixel 9a) in dp.</summary>
    public const double WIDE = 411;

    public static async Task<(Window Window, Navigator Navigator)> ShowAppAsync(TestWorkspace workspace, double width = NARROW, double height = 640)
    {
        Navigator navigator = new();
        ScreenContext context = new(workspace.Services, navigator, new ValueFormatter(new ResourceTextSource(), CultureInfo.GetCultureInfo("en-US")), TimeZoneInfo.Utc);
        await navigator.StartAsync(context).ConfigureAwait(true);
        Window window = new() { Width = width, Height = height, Content = new ShellView { DataContext = new ShellViewModel(navigator) } };
        window.Show();
        Settle();
        return (window, navigator);
    }

    public static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    public static string? NameOf(Control control)
    {
        string? name = AutomationProperties.GetName(control);
        return !string.IsNullOrEmpty(name)
            ? name
            : control switch
            {
                ContentControl { Content: string text } => text,
                TextBlock block => block.Text,
                _ => null,
            };
    }

    public static IEnumerable<T> All<T>(Visual root)
        where T : Control
    {
        return root.GetVisualDescendants().OfType<T>().Where(static control => control.IsEffectivelyVisible);
    }

    public static T Find<T>(Visual root, string name)
        where T : Control
    {
        T[] matches = [.. All<T>(root).Where(control => string.Equals(NameOf(control), name, StringComparison.Ordinal))];
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new Xunit.Sdk.XunitException($"No visible {typeof(T).Name} is named \"{name}\". Names: {string.Join(", ", All<T>(root).Select(NameOf))}"),
            _ => throw new Xunit.Sdk.XunitException($"{matches.Length} visible {typeof(T).Name} controls are named \"{name}\"."),
        };
    }

    public static bool Has<T>(Visual root, string name)
        where T : Control
    {
        return All<T>(root).Any(control => string.Equals(NameOf(control), name, StringComparison.Ordinal));
    }

    public static string Text(string key)
    {
        Assert.True(Application.Current!.TryGetResource(key, theme: null, out object? value), $"No string resource {key}.");
        return Assert.IsType<string>(value);
    }

    public static async Task ClickAsync(Button button)
    {
        Assert.True(button.IsEffectivelyEnabled, $"\"{NameOf(button)}\" is disabled.");
        if (button.Command is Presentation.AsyncCommand command)
        {
            await command.ExecuteAsync().ConfigureAwait(true);
        }
        else
        {
            button.Command?.Execute(button.CommandParameter);
        }

        await WaitAsync().ConfigureAwait(true);
    }

    /// <summary>Lets the asynchronous commands and the layout complete.</summary>
    public static async Task WaitAsync()
    {
        for (int index = 0; index < 5; index++)
        {
            await Task.Delay(1, TestContext.Current.CancellationToken).ConfigureAwait(true);
            Settle();
        }
    }

    /// <summary>
    /// AC-027 and AC-056: each visible control that takes input is at least 48 x 48 dp and has an accessible name.
    /// </summary>
    /// <param name="root">The window or the control to audit.</param>
    /// <returns>One finding per control that fails.</returns>
    public static IReadOnlyList<string> AuditTargets(Visual root)
    {
        List<string> findings = [];
        foreach (Control control in root.GetVisualDescendants().OfType<Control>().Where(IsTarget))
        {
            string name = NameOf(control) ?? (control is ContentControl { Content: Control content } ? All<TextBlock>(content).Select(static block => block.Text).FirstOrDefault() : null) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name) && control is not TextBox)
            {
                findings.Add($"{control.GetType().Name} has no accessible name.");
            }

            if (control.Bounds.Width < 48 || control.Bounds.Height < 48)
            {
                findings.Add(string.Create(CultureInfo.InvariantCulture, $"{control.GetType().Name} \"{name}\" is {control.Bounds.Width:F0} x {control.Bounds.Height:F0} dp."));
            }
        }

        return findings;
    }

    public static void Capture(Window window, string name)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "captures");
        _ = Directory.CreateDirectory(directory);
        Settle();
        using Avalonia.Media.Imaging.WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(directory, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }

    private static bool IsTarget(Control control)
    {
        return control.IsEffectivelyVisible
            && control is Button or ToggleButton or TabStripItem or TextBox or RadioButton
            && control.FindAncestorOfType<ScrollBar>() is null
            && control.TemplatedParent is not TextBox and not ScrollBar and not ScrollViewer;
    }
}
