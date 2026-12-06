using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A choice in the sheet of the weekly schedule: a routine to plan, or a weekday to move a plan to.</summary>
/// <param name="Name">The name of the routine or of the weekday.</param>
/// <param name="SelectCommand">Applies the choice.</param>
internal sealed record ScheduleChoice(string Name, AsyncCommand SelectCommand);
