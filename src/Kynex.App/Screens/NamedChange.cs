namespace Kynex.App.Screens;

/// <summary>A record that a restore adds, removes or replaces, with its name (plan D6 and D7 of issue #19).</summary>
/// <param name="Change">What the restore does to the record, for example "Added from the backup".</param>
/// <param name="Title">The name of the record, for example "Routine: Legs" or the start of a workout.</param>
internal sealed record NamedChange(string Change, string Title);
