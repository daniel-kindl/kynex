namespace Kynex.Core.HeartRate;

/// <summary>The aggregate counts of one recording, for the log. They hold no heart rate value.</summary>
/// <param name="Valid">The notifications that decoded.</param>
/// <param name="Invalid">The notifications that did not decode.</param>
/// <param name="Stored">The samples that the store committed.</param>
/// <param name="ConnectAttempts">The connect attempts.</param>
public sealed record HeartRateCounts(int Valid, int Invalid, int Stored, int ConnectAttempts);
