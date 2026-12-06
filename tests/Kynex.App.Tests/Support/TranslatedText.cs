using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>
/// The text of <see cref="FakeText"/>, with the English name of each built-in exercise written backwards, so that a
/// test can tell a shown name from the stored English name. It stands for a locale that translates the names.
/// </summary>
internal sealed class TranslatedText : ITextSource
{
    private readonly FakeText _english = new();

    public static string Translate(string englishName)
    {
        return new string([.. englishName.Reverse()]);
    }

    public string Get(string key)
    {
        return TryGet(key, out string? text) ? text : _english.Get(key);
    }

    public bool TryGet(string key, [NotNullWhen(true)] out string? text)
    {
        ExerciseDefinition? exercise = BuiltInExercises.All.SingleOrDefault(candidate => string.Equals(TextKey.ExerciseName(candidate.BuiltInKey!), key, StringComparison.Ordinal));
        if (exercise is not null)
        {
            text = Translate(exercise.Name);
            return true;
        }

        return _english.TryGet(key, out text);
    }
}
