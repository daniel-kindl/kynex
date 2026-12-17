using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kynex.ReleaseTool;

/// <summary>
/// Checks a signed release before the workflow publishes it. The folder must have exactly one APK that is named for the
/// version, the APK must be signed once with the pinned certificate and must agree with the release version, and the release
/// must have notes.
/// </summary>
internal static class ReleaseCheck
{
    private const string APK_EXTENSION = ".apk";

    /// <summary>The ABIs that a universal Kynex APK must have.</summary>
    private static readonly string[] UniversalAbis = ["arm64-v8a", "x86_64"];

    /// <summary>Checks a signed release.</summary>
    /// <param name="draft">The folder with the APK, the version and the notes.</param>
    /// <param name="badging">The facts of its APK from aapt2, or null when aapt2 gave none.</param>
    /// <param name="signers">The certificate digests of its APK from apksigner.</param>
    /// <param name="certificateSha256">The pinned certificate SHA-256 in lowercase hex.</param>
    /// <returns>The problems. An empty list means that the release is complete.</returns>
    public static IReadOnlyList<ReleaseProblem> Run(ReleaseDraft draft, ApkBadging? badging, IReadOnlyList<string> signers, string certificateSha256)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(signers);
        ArgumentException.ThrowIfNullOrWhiteSpace(certificateSha256);
        List<ReleaseProblem> problems = [];
        string[] names = [.. Directory.EnumerateFileSystemEntries(draft.Folder).Select(static path => Path.GetFileName(path))];
        string[] apks = [.. names.Where(static name => name.EndsWith(APK_EXTENSION, StringComparison.OrdinalIgnoreCase))];
        if (apks.Length != 1)
        {
            problems.Add(ReleaseProblem.NotOneApk);
        }

        if (names.Length != apks.Length)
        {
            problems.Add(ReleaseProblem.ExtraAsset);
        }

        if (apks.Length == 1 && !string.Equals(apks[0], ApkName(draft.Version), StringComparison.Ordinal))
        {
            problems.Add(ReleaseProblem.ApkName);
        }

        if (string.IsNullOrWhiteSpace(draft.Notes))
        {
            problems.Add(ReleaseProblem.NoReleaseNotes);
        }

        problems.AddRange(SignerProblems(signers, certificateSha256));
        problems.AddRange(BadgingProblems(draft, badging));
        return problems;
    }

    private static string ApkName(string version)
    {
        return "kynex-" + version + APK_EXTENSION;
    }

    private static List<ReleaseProblem> SignerProblems(IReadOnlyList<string> signers, string certificateSha256)
    {
        return signers switch
        {
            [string only] when string.Equals(only, certificateSha256, StringComparison.Ordinal) => [],
            [_] => [ReleaseProblem.ForeignCertificate],
            _ => [ReleaseProblem.NotOneSigner],
        };
    }

    private static List<ReleaseProblem> BadgingProblems(ReleaseDraft draft, ApkBadging? badging)
    {
        if (badging is null)
        {
            return [ReleaseProblem.BadgingUnreadable];
        }

        List<ReleaseProblem> problems = [];
        if (!string.Equals(badging.PackageName, ReleaseIdentity.APPLICATION_ID, StringComparison.Ordinal))
        {
            problems.Add(ReleaseProblem.ForeignApplication);
        }

        if (!string.Equals(badging.VersionName, draft.Version, StringComparison.Ordinal) || badging.VersionCode != draft.VersionCode)
        {
            problems.Add(ReleaseProblem.VersionMismatch);
        }

        if (!UniversalAbis.All(abi => badging.Abis.Contains(abi, StringComparer.Ordinal)))
        {
            problems.Add(ReleaseProblem.NotUniversal);
        }

        return problems;
    }
}
