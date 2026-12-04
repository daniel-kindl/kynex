using System;
using Kynex.Core.Training;

namespace Kynex.Core.Tests.Training;

/// <summary>Creates exercises for tests.</summary>
internal static class Exercises
{
    public static ExerciseDefinition Custom(string name, MeasurementForm form)
    {
        return new ExerciseDefinition(Guid.NewGuid(), name, form, BuiltInKey: null, IsArchived: false);
    }

    public static ExerciseSnapshot Snapshot(string name, MeasurementForm form)
    {
        return new ExerciseSnapshot(Guid.NewGuid(), builtInKey: null, name, form);
    }
}
