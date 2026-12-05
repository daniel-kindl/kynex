using System;

namespace Kynex.Core.HeartRate;

/// <summary>
/// The time at which the phone received a heart rate entry (HR-001 step 1). A standard HRS notification has no time of
/// its own, so this is the phone receipt time, not the time at which the sensor measured.
/// </summary>
/// <param name="Utc">The receipt instant from the monotonic clock of the process.</param>
/// <param name="Elapsed">The monotonic time of receipt. On Android, it is the time since boot with the sleep time.</param>
public sealed record HeartRateReceipt(DateTimeOffset Utc, TimeSpan Elapsed);
