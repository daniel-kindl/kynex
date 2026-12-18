using System;
using Kynex.Core.Updates;

namespace Kynex.Tests;

internal static class UpdateFixtures
{
    public const string PACKAGE = "dev.danielkindl.kynex";
    public const long APK_SIZE = 1234;

    public static readonly string SIGNER = new('a', 64);

    public static PublishedRelease Release(string tag, string? apkName = null)
    {
        string name = apkName ?? $"kynex-{tag.TrimStart('v')}.apk";
        Uri url = new($"https://github.com/daniel-kindl/kynex/releases/download/{tag}/{name}");
        return new PublishedRelease(tag, IsDraft: false, IsPrerelease: false, [new ReleaseAsset(name, url, APK_SIZE, Sha256: null)]);
    }

    public static ApkFacts Facts(long versionCode = 300)
    {
        return new ApkFacts(PACKAGE, versionCode, [SIGNER]);
    }
}
