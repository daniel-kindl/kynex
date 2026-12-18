namespace Kynex.App.Screens;

/// <summary>A set that the workout plans and the user has not recorded. It is never shown as recorded.</summary>
/// <param name="Number">The position of the set, as text, such as "Set 3".</param>
/// <param name="Values">The target values, such as "100 kg × 5".</param>
/// <param name="Name">The accessible name: the number, that the set is planned, and the values.</param>
internal sealed record PlannedSetItem(string Number, string Values, string Name);
