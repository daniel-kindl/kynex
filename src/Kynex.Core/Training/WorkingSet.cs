using System;

namespace Kynex.Core.Training;

/// <summary>One recorded strength effort that counts toward training.</summary>
/// <param name="Id">The stable identifier of the set.</param>
/// <param name="Measurement">The values of the set in the measurement form of its activity.</param>
/// <param name="CompletedAt">The UTC instant when the user completed the set.</param>
public sealed record WorkingSet(Guid Id, SetMeasurement Measurement, DateTimeOffset CompletedAt);
