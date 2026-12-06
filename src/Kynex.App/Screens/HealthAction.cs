namespace Kynex.App.Screens;

/// <summary>The one action of the Health Connect line.</summary>
internal enum HealthAction
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>Asks for the permissions for the first time.</summary>
    Connect = 1,

    /// <summary>Asks again for a permission that is missing.</summary>
    Allow = 2,

    /// <summary>Tries the waiting changes and reads again now.</summary>
    Retry = 3,
}
