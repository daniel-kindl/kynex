namespace Kynex.ReleaseTool;

/// <summary>The identity that a release APK must have: the application ID and the signing certificate of the owner.</summary>
internal static class ReleaseIdentity
{
    /// <summary>The Android application ID.</summary>
    public const string APPLICATION_ID = "dev.danielkindl.kynex";

    /// <summary>The SHA-256 fingerprint of the APK signing certificate in lowercase hex. It is public, not a secret.</summary>
    public const string CERTIFICATE_SHA256 = "064aeaf5f5719d907b9b2c6e61ae1cfdb2a176a5f4f0dd211dca1db6e4c2becd";
}
