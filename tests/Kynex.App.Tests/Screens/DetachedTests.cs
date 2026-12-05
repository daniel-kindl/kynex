using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Xunit;

namespace Kynex.App.Tests.Screens;

public sealed class DetachedTests
{
    [Fact]
    public void AFailedDetachedTaskGivesItsExceptionToTheUiThread()
    {
        RecordingContext context = new();
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            InvalidOperationException failure = new("planted");
            Detached.Run(Task.FromException(failure));

            (SendOrPostCallback callback, object? state) = Assert.Single(context.Posted);
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => callback(state));
            Assert.Same(failure, thrown);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void ADetachedTaskThatSucceedsPostsNothing()
    {
        RecordingContext context = new();
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            Detached.Run(Task.CompletedTask);

            Assert.Empty(context.Posted);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private sealed class RecordingContext : SynchronizationContext
    {
        public List<(SendOrPostCallback Callback, object? State)> Posted { get; } = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            Posted.Add((d, state));
        }
    }
}
