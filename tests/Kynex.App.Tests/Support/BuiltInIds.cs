using System;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Finds the identifier of a built-in exercise by its key. It is apart from <see cref="TestWorkspace"/>, so the workspace
/// stays below the class coupling limit of CA1506.
/// </summary>
internal static class BuiltInIds
{
    public static Guid Of(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal)).Id;
    }
}
