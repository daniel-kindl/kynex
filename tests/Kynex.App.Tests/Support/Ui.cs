using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Runs test code on the UI thread of one headless Avalonia session for the test process.
/// Avalonia.Headless.XUnit 12.2.1 does not support xunit.v3 4, so the tests use the session directly.
/// </summary>
internal static class Ui
{
    private static readonly Lazy<HeadlessUnitTestSession> s_session = new(
        StartSession,
        LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly SemaphoreSlim s_gate = new(1, 1);
    private static readonly AsyncLocal<bool> s_entered = new();
    private static readonly List<Window> s_opened = [];

    public static Task RunAsync(Action action)
    {
        return RunAsync(() =>
        {
            action();
            return Task.CompletedTask;
        });
    }

    public static async Task DrainAsync(Action settle)
    {
        CancellationToken cancel = TestContext.Current.CancellationToken;
        for (int index = 0; index < 2; index++)
        {
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background, cancel).GetTask().ConfigureAwait(true);
            settle();
        }
    }

    public static void Capture(Window window, string name, Action settle)
    {
        settle();
        if (!string.Equals(Environment.GetEnvironmentVariable("KYNEX_SAVE_CAPTURES"), "1", StringComparison.Ordinal))
        {
            return;
        }

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        string directory = Path.Combine(AppContext.BaseDirectory, "captures");
        _ = Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, name + ".png"), new PngBitmapEncoderOptions());
    }

    public static async Task RunAsync(Func<Task> action)
    {
        CancellationToken cancel = TestContext.Current.CancellationToken;
        if (s_entered.Value)
        {
            _ = await DispatchAsync(action, cancel).ConfigureAwait(false);
            return;
        }

        await s_gate.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            s_entered.Value = true;
            _ = await DispatchAsync(action, cancel).ConfigureAwait(false);
        }
        finally
        {
            s_entered.Value = false;
            _ = s_gate.Release();
        }
    }

    private static HeadlessUnitTestSession StartSession()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(TestApp));
        _ = session.Dispatch(
            static () => Window.WindowOpenedEvent.AddClassHandler<Window>(OnWindowOpened, RoutingStrategies.Direct),
            CancellationToken.None).GetAwaiter().GetResult();
        return session;
    }

    private static void OnWindowOpened(Window window, RoutedEventArgs e)
    {
        s_opened.Add(window);
    }

    private static Task<bool> DispatchAsync(Func<Task> action, CancellationToken cancel)
    {
        // The session has no overload for Func<Task>. Dispatch<Task> would return when the work starts, not when it ends.
        return s_session.Value.Dispatch(
            async () =>
            {
                int start = s_opened.Count;
                try
                {
                    await action().ConfigureAwait(true);
                }
                finally
                {
                    CloseOpened(start);
                }

                return true;
            },
            cancel);
    }

    private static void CloseOpened(int start)
    {
        for (int index = s_opened.Count - 1; index >= start; index--)
        {
            Window window = s_opened[index];
            s_opened.RemoveAt(index);
            if (window.IsVisible)
            {
                window.Close();
            }
        }
    }
}
