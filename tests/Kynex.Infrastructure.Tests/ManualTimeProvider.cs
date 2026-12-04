using System;

namespace Kynex.Infrastructure.Tests;

/// <summary>A clock that moves only when a test moves it.</summary>
/// <param name="start">The first UTC instant of the clock.</param>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    public void Advance(TimeSpan duration)
    {
        _now += duration;
    }
}
