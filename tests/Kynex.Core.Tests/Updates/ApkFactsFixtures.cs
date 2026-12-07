using System;
using System.Collections.Generic;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>The facts of an APK that agrees with a manifest.</summary>
internal static class ApkFactsFixtures
{
    public static ApkFacts Of(UpdateManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return new ApkFacts(manifest.ApplicationId, manifest.VersionCode, manifest.Version.ToString(), manifest.MinSdk, [manifest.SigningCertificateSha256]);
    }

    public static IReadOnlyList<string> OtherCertificate { get; } = [new string('e', 64)];
}
