namespace Kynex.Android.Smoke;

/// <summary>The result of one smoke check.</summary>
/// <param name="Check">The check ID, for example ble.scan.</param>
/// <param name="Outcome">The outcome of the check.</param>
/// <param name="Detail">A detail without health data.</param>
internal sealed record SmokeResult(string Check, SmokeOutcome Outcome, string Detail);
