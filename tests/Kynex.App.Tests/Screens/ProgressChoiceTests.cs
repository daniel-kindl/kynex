using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-060: new choices keep each shown choice that stays, so that its control keeps the keyboard focus. The list then
/// has the new order and the new selection.
/// </summary>
public sealed class ProgressChoiceTests
{
    [Fact]
    public void AChoiceThatStaysKeepsItsInstanceAndTakesTheNewSelection()
    {
        ObservableCollection<ProgressChoice> shown = [Choice("a"), Choice("b", selected: true)];
        ProgressChoice a = shown[0];

        IReadOnlyList<ProgressChoice> added = ProgressChoice.Update(shown, [Choice("a", selected: true), Choice("b")]);

        Assert.Empty(added);
        Assert.Same(a, shown[0]);
        Assert.Equal(["a", "b"], Labels(shown), StringComparer.Ordinal);
        Assert.Equal([true, false], shown.Select(static choice => choice.IsSelected));
    }

    [Fact]
    public void NewChoicesGoInTheirPlaceAndReturnInTheOrderOfTheList()
    {
        ObservableCollection<ProgressChoice> shown = [Choice("b"), Choice("d")];
        ProgressChoice b = shown[0];
        ProgressChoice d = shown[1];

        IReadOnlyList<ProgressChoice> added = ProgressChoice.Update(shown, [Choice("a"), Choice("b"), Choice("c"), Choice("d"), Choice("e")]);

        Assert.Equal(["a", "b", "c", "d", "e"], Labels(shown), StringComparer.Ordinal);
        Assert.Equal(["a", "c", "e"], Labels(added), StringComparer.Ordinal);
        Assert.Same(b, shown[1]);
        Assert.Same(d, shown[3]);
    }

    [Fact]
    public void AChoiceThatIsNotInTheNewChoicesGoesAway()
    {
        ObservableCollection<ProgressChoice> shown = [Choice("a"), Choice("b"), Choice("c")];
        ProgressChoice c = shown[2];

        IReadOnlyList<ProgressChoice> added = ProgressChoice.Update(shown, [Choice("c", selected: true)]);

        Assert.Empty(added);
        Assert.Same(c, Assert.Single(shown));
        Assert.True(c.IsSelected);
    }

    [Fact]
    public void ChoicesInANewOrderMoveAndKeepTheSelectionOfTheirKey()
    {
        // Muscle groups show the largest share first, so a new period can change their order.
        ObservableCollection<ProgressChoice> shown = [Choice("a", selected: true), Choice("b"), Choice("c")];
        ProgressChoice a = shown[0];
        ProgressChoice c = shown[2];

        IReadOnlyList<ProgressChoice> added = ProgressChoice.Update(shown, [Choice("c"), Choice("b"), Choice("a", selected: true)]);

        Assert.Empty(added);
        Assert.Equal(["c", "b", "a"], Labels(shown), StringComparer.Ordinal);
        Assert.Same(c, shown[0]);
        Assert.Same(a, shown[2]);
        Assert.Equal([false, false, true], shown.Select(static choice => choice.IsSelected));
    }

    [Fact]
    public void AChoiceWithTheSameKeyAndANewLabelReplacesTheShownChoice()
    {
        ObservableCollection<ProgressChoice> shown = [Choice("a", label: "Old name")];

        IReadOnlyList<ProgressChoice> added = ProgressChoice.Update(shown, [Choice("a", label: "New name")]);

        Assert.Equal(["New name"], Labels(shown), StringComparer.Ordinal);
        Assert.Same(shown[0], Assert.Single(added));
    }

    private static ProgressChoice Choice(string key, bool selected = false, string? label = null)
    {
        return new ProgressChoice("Group", label ?? key, static () => Task.CompletedTask) { Key = key, IsSelected = selected };
    }

    private static string[] Labels(IEnumerable<ProgressChoice> choices)
    {
        return [.. choices.Select(static choice => choice.Label)];
    }
}
