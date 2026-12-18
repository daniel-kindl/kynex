using System;

namespace Kynex.Core.Updates;

/// <summary>R22: decides whether a downloaded APK may go to the Android installer.</summary>
public static class ApkCheck
{
    /// <summary>
    /// Passes the APK only when Android could read it, its package is the installed app, its version code is the offered
    /// one, and it has exactly one signer, the certificate of the installed app.
    /// </summary>
    /// <param name="facts">What Android read from the file, or null when it could not read it.</param>
    /// <param name="installed">The installed app.</param>
    /// <param name="offer">The offered release.</param>
    /// <returns><see cref="UpdateProblem.None"/>, or the reason to refuse the file.</returns>
    public static UpdateProblem Verify(ApkFacts? facts, InstalledApp installed, UpdateOffer offer)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(offer);
        return facts switch
        {
            null => UpdateProblem.NotAnApk,
            _ when !string.Equals(facts.PackageName, installed.PackageName, StringComparison.Ordinal) => UpdateProblem.WrongPackage,
            _ when facts.VersionCode != offer.VersionCode => UpdateProblem.WrongVersion,
            _ when !IsSignedBy(facts, installed.Signer) => UpdateProblem.WrongSigner,
            _ => UpdateProblem.None,
        };
    }

    private static bool IsSignedBy(ApkFacts facts, string signer)
    {
        return facts.Signers is [string only] && string.Equals(only, signer, StringComparison.OrdinalIgnoreCase);
    }
}
