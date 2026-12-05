using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Runs test code on the UI thread of one headless Avalonia session for the test process.
/// Avalonia.Headless.XUnit 12.2.1 does not support xunit.v3 4, so the tests use the session directly.
/// </summary>
internal static class Ui
{
    private static readonly Lazy<HeadlessUnitTestSession> s_session = new(
        () => HeadlessUnitTestSession.StartNew(typeof(TestApp)),
        LazyThreadSafetyMode.ExecutionAndPublication);

    public static Task RunAsync(Action action)
    {
        return s_session.Value.Dispatch(action, TestContext.Current.CancellationToken);
    }

    public static Task RunAsync(Func<Task> action)
    {
        // The session has no overload for Func<Task>. Dispatch<Task> would return when the work starts, not when it ends.
        return s_session.Value.Dispatch(
            async () =>
            {
                await action().ConfigureAwait(true);
                return true;
            },
            TestContext.Current.CancellationToken);
    }
}
