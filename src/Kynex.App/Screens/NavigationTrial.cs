using System;

namespace Kynex.App.Screens;

/// <summary>One timed screen transition of the PERF-001 navigation benchmark (AC-039).</summary>
/// <param name="Transition">The transition, for example "train-history".</param>
/// <param name="Duration">The time from the request to the settled screen with its data, or null for a failed or timed-out trial.</param>
public sealed record NavigationTrial(string Transition, TimeSpan? Duration);
