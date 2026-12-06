using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.HealthSync;

/// <summary>A completed workout and its heart rate ledger, read in one transaction for the export.</summary>
/// <param name="Session">The completed workout.</param>
/// <param name="Ledger">Its heart rate ledger.</param>
public sealed record HealthWorkoutSource(WorkoutSession Session, IReadOnlyList<HeartRateEntry> Ledger);
