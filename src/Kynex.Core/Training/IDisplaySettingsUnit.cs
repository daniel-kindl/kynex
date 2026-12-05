namespace Kynex.Core.Training;

/// <summary>Reads and writes the display units inside the transaction of a unit.</summary>
public interface IDisplaySettingsUnit
{
    /// <summary>Reads the display units that the user set.</summary>
    /// <returns>The units, or null when the user did not set them.</returns>
    DisplayUnits? FindDisplayUnits();

    /// <summary>Writes the display units.</summary>
    /// <param name="units">The units.</param>
    void SaveDisplayUnits(DisplayUnits units);
}
