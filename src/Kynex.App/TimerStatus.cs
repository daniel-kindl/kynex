using System;

namespace Kynex.App;

/// <summary>A snapshot of the timer that counts, for a host that shows it without a screen.</summary>
/// <param name="Kind">What counts.</param>
/// <param name="Name">The exercise of a timed set, or an empty text.</param>
/// <param name="SetNumber">The number of the timed set, or 0.</param>
/// <param name="Time">The time to the end of a countdown, or the time past the target of the overtime.</param>
/// <param name="RunId">The identity of the timed set run, which a Stop action carries so a late action cannot stop a later set. Empty for a rest.</param>
public sealed record TimerStatus(TimerKind Kind, string Name, int SetNumber, TimeSpan Time, Guid RunId = default)
{
    /// <summary>Gets the status of no timer.</summary>
    public static TimerStatus None { get; } = new(TimerKind.None, string.Empty, 0, TimeSpan.Zero);

    /// <summary>Gets a value indicating whether the status has a Stop action: the lead-in, the run and the overtime of a timed set.</summary>
    public bool CanStop => Kind is TimerKind.LeadIn or TimerKind.Run or TimerKind.Overtime;

    /// <summary>Gets a value indicating whether the time counts down to an end, and does not count up.</summary>
    public bool CountsDown => Kind is TimerKind.LeadIn or TimerKind.Run or TimerKind.Rest;
}
