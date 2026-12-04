using System;

namespace Kynex.Core.Training;

/// <summary>One recorded strength effort that counts toward training.</summary>
/// <param name="Id">The stable identifier of the set.</param>
/// <param name="WeightKilograms">The weight in kilograms.</param>
/// <param name="Repetitions">The number of repetitions.</param>
/// <param name="CompletedAt">The UTC instant when the user completed the set.</param>
public sealed record WorkingSet(Guid Id, decimal WeightKilograms, int Repetitions, DateTimeOffset CompletedAt);
