using System;

namespace Kynex.Core.Training;

/// <summary>What a timed set needs when it starts: the lead-in and the end mode.</summary>
/// <param name="LeadIn">The lead-in before the run.</param>
/// <param name="CountsOnPastTarget">True when the exercise counts on past the target until Stop.</param>
public sealed record TimedSetStart(TimeSpan LeadIn, bool CountsOnPastTarget);
