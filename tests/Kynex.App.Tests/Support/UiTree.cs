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
    /// <summary>The narrowest supported phone width in dp.</summary>
    public const double NARROW = 320;

    /// <summary>The width of the reference device (Pixel 9a) in dp.</summary>
    public const double WIDE = 411;

    public static async Task<(Window Window, Navigator Navigator)> ShowAppAsync(TestWorkspace workspace, double width = NARROW, double height = 640, double textScale = 1)
    {
        Navigator navigator = new();
        ScreenContext context = new(workspace.Services, navigator, new ValueFormatter(new ResourceTextSource(), CultureInfo.GetCultureInfo("en-US")));
        await navigator.StartAsync(context).ConfigureAwait(true);
        ShellView shell = new() { DataContext = new ShellViewModel(navigator, workspace.Services.Updates) };
        App.Theme.TextScale.Apply(shell, size => size * textScale);
        Window window = new() { Width = width, Height = height, Content = shell };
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

    /// <summary>Scrolls the row of an item into view in the list that has it, so that a list that builds only the rows on the screen builds it.</summary>
    /// <param name="root">The window.</param>
    /// <param name="item">The item of the row.</param>
    public static void ScrollIntoView(Visual root, object item)
    {
        All<ItemsControl>(root).Single(list => list.Items.Contains(item)).ScrollIntoView(item);
        Settle();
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

    /// <summary>Finds the title of a screen: the text block with this text and the heading level 1.</summary>
    /// <param name="root">The window.</param>
    /// <param name="key">The key of the string resource of the title.</param>
    /// <returns>The title.</returns>
    public static TextBlock Title(Visual root, string key)
    {
        string text = Text(key);
        return All<TextBlock>(root).Single(block => string.Equals(block.Text, text, StringComparison.Ordinal) && AutomationProperties.GetHeadingLevel(block) == 1);
    }

    public static bool Has<T>(Visual root, string name)
        where T : Control
    {
        return All<T>(root).Any(control => string.Equals(NameOf(control), name, StringComparison.Ordinal));
    }

    /// <summary>Tells whether a visible icon draws the geometry of a resource.</summary>
    /// <param name="root">The window.</param>
    /// <param name="key">The key of the icon geometry, for example "IconSets".</param>
    /// <returns>True when a visible path has the geometry.</returns>
    public static bool HasIcon(Visual root, string key)
    {
        Assert.True(Application.Current!.TryGetResource(key, theme: null, out object? geometry), $"No icon resource {key}.");
        return All<Avalonia.Controls.Shapes.Path>(root).Any(path => ReferenceEquals(path.Data, geometry));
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

    /// <summary>Opens Settings with its item of the bottom navigation.</summary>
    /// <param name="window">The window that shows a top-level screen.</param>
    /// <returns>A task that completes when the settings show.</returns>
    public static async Task OpenSettingsAsync(Window window)
    {
        Find<TabStrip>(window, Text("NavigationLabel")).SelectedIndex = (int)Tab.Settings;
        await WaitAsync().ConfigureAwait(true);
    }

    /// <summary>Opens the workout sheet with the title of the active workout.</summary>
    /// <param name="window">The window that shows the active workout.</param>
    /// <returns>A task that completes when the sheet shows.</returns>
    public static async Task OpenWorkoutSheetAsync(Window window)
    {
        string suffix = Text("OpenWorkoutSheet");
        Button title = All<Button>(window).Single(button => NameOf(button)?.EndsWith(suffix, StringComparison.Ordinal) == true);
        await ClickAsync(title).ConfigureAwait(true);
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

    public static void Capture(Window window, string name)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "captures");
        _ = Directory.CreateDirectory(directory);
        Settle();
        using Avalonia.Media.Imaging.WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(directory, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }
}
