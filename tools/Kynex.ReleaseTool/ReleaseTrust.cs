using System;
using Kynex.Core.Updates;

namespace Kynex.ReleaseTool;

/// <summary>Selects the pins that the tool checks a release against.</summary>
internal static class ReleaseTrust
{
    /// <summary>
    /// Returns the production pins of the app, or the test pins of a dry run. A dry run must give both test pins, so that
    /// it never mixes a test key with a production pin.
    /// </summary>
    /// <param name="publicKey">The base64 Ed25519 public key of a dry run, or null.</param>
    /// <param name="certificate">The certificate SHA-256 of a dry run in lowercase hex, or null.</param>
    /// <returns>The pins.</returns>
    /// <exception cref="ArgumentException">Only one test pin is given, or a test pin has the wrong form.</exception>
    public static UpdateTrust From(string? publicKey, string? certificate)
    {
        if (publicKey is null && certificate is null)
        {
            return UpdateTrust.Production;
        }

        if (publicKey is null || certificate is null)
        {
            throw new ArgumentException("A dry run needs both the test public key and the test certificate.", publicKey is null ? nameof(publicKey) : nameof(certificate));
        }

        UpdateTrust production = UpdateTrust.Production;
        return new UpdateTrust(production.Repository, production.ApplicationId, Convert.FromBase64String(publicKey), certificate);
    }
}
