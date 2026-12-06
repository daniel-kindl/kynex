namespace Kynex.App.Screens;

/// <summary>The tone of the Health Connect line. Each tone has its own icon, so the line does not depend on color alone.</summary>
internal enum HealthTone
{
    /// <summary>Nothing to do: an info icon.</summary>
    Neutral = 0,

    /// <summary>Health Connect has each change: a check icon.</summary>
    Good = 1,

    /// <summary>The user can act: an alert icon.</summary>
    Attention = 2,
}
