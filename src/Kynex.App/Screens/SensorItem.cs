using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A sensor that the search found.</summary>
/// <param name="Name">The shown name.</param>
/// <param name="ActionName">The accessible name of the button that selects it.</param>
/// <param name="IsPreferred">True when it is the preferred sensor.</param>
/// <param name="SelectCommand">Selects it.</param>
internal sealed record SensorItem(string Name, string ActionName, bool IsPreferred, AsyncCommand SelectCommand);
