using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A target of the selected routine activity: a proposed set that a workout from the routine offers.</summary>
/// <param name="Number">The position of the target, as text, such as "Target 2".</param>
/// <param name="Values">The values, such as "100 kg × 5".</param>
/// <param name="EditName">The accessible name of the change action.</param>
/// <param name="RemoveName">The accessible name of the remove action.</param>
/// <param name="EditCommand">Loads the target into the inputs to change it.</param>
/// <param name="RemoveCommand">Asks to remove the target.</param>
internal sealed record TargetItem(string Number, string Values, string EditName, string RemoveName, AsyncCommand EditCommand, AsyncCommand RemoveCommand);
