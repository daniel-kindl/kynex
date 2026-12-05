using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A recorded set of the selected activity.</summary>
/// <param name="SetId">The set.</param>
/// <param name="Number">The position of the set, as text, such as "Set 2".</param>
/// <param name="Values">The values, such as "100 kg × 5".</param>
/// <param name="EditName">The accessible name of the correct action.</param>
/// <param name="RemoveName">The accessible name of the remove action.</param>
/// <param name="EditCommand">Loads the set into the inputs to correct it.</param>
/// <param name="RemoveCommand">Asks to remove the set.</param>
internal sealed record SetItem(Guid SetId, string Number, string Values, string EditName, string RemoveName, AsyncCommand EditCommand, AsyncCommand RemoveCommand);
