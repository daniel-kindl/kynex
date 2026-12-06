using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Text;

/// <summary>AC-040: the name of each built-in exercise is a string resource that its key selects.</summary>
public sealed class ExerciseNameResourceTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void EachBuiltInExerciseHasAStringResource()
    {
        string[] keys = ResourceKeys();
        string[] missing = [.. BuiltInExercises.All
            .Select(static exercise => TextKey.ExerciseName(exercise.BuiltInKey!))
            .Where(key => !keys.Contains(key, StringComparer.Ordinal))];

        Assert.Empty(missing);
    }

    [Fact]
    public void EachMuscleGroupHasAStringResource()
    {
        string[] keys = ResourceKeys();
        string[] missing = [.. Enum.GetValues<MuscleGroup>()
            .Select(static group => TextKey.Muscle(group))
            .Where(key => !keys.Contains(key, StringComparer.Ordinal))];

        Assert.Empty(missing);
    }

    [Fact]
    public void NoExerciseNameResourceBelongsToAnUnknownKey()
    {
        string[] known = [.. BuiltInExercises.All.Select(static exercise => TextKey.ExerciseName(exercise.BuiltInKey!))];
        string[] unknown = [.. ResourceKeys()
            .Where(key => key.StartsWith(TextKey.ExerciseName(string.Empty), StringComparison.Ordinal) && !known.Contains(key, StringComparer.Ordinal))];

        Assert.Empty(unknown);
    }

    [Fact]
    public Task TheApplicationResolvesTheNameOfEachBuiltInExercise()
    {
        return Ui.RunAsync(() =>
        {
            ResourceTextSource source = new();
            string[] unresolved = [.. BuiltInExercises.All
                .Where(exercise => !source.TryGet(TextKey.ExerciseName(exercise.BuiltInKey!), out string? text) || string.IsNullOrWhiteSpace(text))
                .Select(static exercise => exercise.BuiltInKey!)];

            Assert.Empty(unresolved);
        });
    }

    private static string[] ResourceKeys()
    {
        return [.. XDocument.Load(Path.Combine(RepositoryFiles.AppSource, "Text", "Strings.axaml"))
            .Descendants(Xaml + "String")
            .Select(static element => (string)element.Attribute(Xaml + "Key")!)];
    }
}
