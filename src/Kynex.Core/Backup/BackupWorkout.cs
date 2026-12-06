using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.Core.Backup;

/// <summary>A completed workout in a backup file, with its heart rate ledger and its zone views.</summary>
/// <param name="Session">The completed workout session.</param>
/// <param name="HeartRate">The heart rate ledger in the order of receipt.</param>
/// <param name="Zones">The zone views by revision.</param>
public sealed record BackupWorkout(WorkoutSession Session, IReadOnlyList<HeartRateEntry> HeartRate, IReadOnlyList<SessionZoneView> Zones);
