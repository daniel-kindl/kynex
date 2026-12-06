namespace Kynex.App;

/// <summary>The state of one Health Connect permission of the sync, as Android reports it.</summary>
/// <param name="Granted">A value indicating whether the user granted the permission.</param>
/// <param name="Rationale">A value indicating whether Android gives a rationale for the permission now.</param>
/// <param name="RationaleBefore">A value indicating whether Android gave a rationale for the permission before.</param>
public readonly record struct HealthPermissionState(bool Granted, bool Rationale, bool RationaleBefore);
