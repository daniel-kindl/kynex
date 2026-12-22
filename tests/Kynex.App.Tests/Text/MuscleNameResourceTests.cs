using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Xunit;

namespace Kynex.App.Tests.Text;

/// <summary>R11: the name of each muscle group is a string resource.</summary>
public sealed class MuscleNameResourceTests
{
    [Fact]
    public Task TheApplicationResolvesTheNameOfEachMuscleGroup()
    {
        return Ui.RunAsync(() =>
        {
            ResourceTextSource source = new();

            Assert.Equal(
                ["Back", "Biceps", "Calves", "Chest", "Core", "Forearms", "Glutes", "Hamstrings", "Quadriceps", "Shoulders", "Triceps"],
                MuscleWeek.Muscles.Select(muscle => source.TryGet(TextKey.Muscle(muscle), out string? text) ? text : null).Order(StringComparer.Ordinal),
                StringComparer.Ordinal);
        });
    }
}
