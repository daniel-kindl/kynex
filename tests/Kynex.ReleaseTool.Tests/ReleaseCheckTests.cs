using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>
/// Before the workflow publishes a release, the check needs exactly one universal APK that is named for the version, is signed
/// once with the pinned certificate, agrees with the release version, and comes with release notes.
/// </summary>
public sealed class ReleaseCheckTests : IDisposable
{
    private const string VERSION = "1.3.0";
    private const string APK = "kynex-1.3.0.apk";
    private const string NOTES = "Synthetic notes.";
    private const string CERTIFICATE = "064aeaf5f5719d907b9b2c6e61ae1cfdb2a176a5f4f0dd211dca1db6e4c2becd";

    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-release-check-").FullName;
    private string _badging = ReleaseSamples.Badging("dev.danielkindl.kynex", 13, VERSION);
    private string _signers = ReleaseSamples.Signers(CERTIFICATE);

    public ReleaseCheckTests()
    {
        File.WriteAllBytes(Path.Combine(_folder, APK), [1, 2, 3]);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void ACompleteReleasePasses()
    {
        Assert.Empty(Run());
    }

    [Fact]
    public void TheProductionCertificateIsPinned()
    {
        Assert.Equal(CERTIFICATE, ReleaseIdentity.CERTIFICATE_SHA256);
    }

    [Fact]
    public void ALeftOverFileFails()
    {
        File.WriteAllText(Path.Combine(_folder, "kynex-manifest.json"), "{}");

        Assert.Equal([ReleaseProblem.ExtraAsset], Run());
    }

    [Fact]
    public void ASecondApkFails()
    {
        File.WriteAllBytes(Path.Combine(_folder, "kynex-1.3.0-arm64.apk"), [1]);

        Assert.Contains(ReleaseProblem.NotOneApk, Run());
    }

    [Fact]
    public void NoApkFails()
    {
        File.Delete(Path.Combine(_folder, APK));

        Assert.Contains(ReleaseProblem.NotOneApk, Run());
    }

    [Fact]
    public void AnApkWithAnotherNameFails()
    {
        File.Move(Path.Combine(_folder, APK), Path.Combine(_folder, "kynex.apk"));

        Assert.Equal([ReleaseProblem.ApkName], Run());
    }

    [Fact]
    public void AnApkWithAnotherCertificateFails()
    {
        _signers = ReleaseSamples.Signers(new string('d', 64));

        Assert.Equal([ReleaseProblem.ForeignCertificate], Run());
    }

    [Fact]
    public void AnApkWithTwoSignersFails()
    {
        _signers = ReleaseSamples.Signers(CERTIFICATE, CERTIFICATE);

        Assert.Equal([ReleaseProblem.NotOneSigner], Run());
    }

    [Fact]
    public void AnApkWithNoSignerFails()
    {
        _signers = string.Empty;

        Assert.Equal([ReleaseProblem.NotOneSigner], Run());
    }

    [Theory]
    [InlineData("dev.danielkindl.kynex", 14, "1.3.0", "'arm64-v8a' 'x86_64'", nameof(ReleaseProblem.VersionMismatch))]
    [InlineData("dev.danielkindl.kynex", 13, "1.3.1", "'arm64-v8a' 'x86_64'", nameof(ReleaseProblem.VersionMismatch))]
    [InlineData("dev.danielkindl.kynex", 13, "1.3.0", "'arm64-v8a'", nameof(ReleaseProblem.NotUniversal))]
    [InlineData("dev.danielkindl.kynex.smoke", 13, "1.3.0", "'arm64-v8a' 'x86_64'", nameof(ReleaseProblem.ForeignApplication))]
    public void AnApkThatDoesNotAgreeWithTheReleaseFails(string packageName, long versionCode, string versionName, string abis, string expected)
    {
        _badging = ReleaseSamples.Badging(packageName, versionCode, versionName, abis: abis);

        Assert.Equal([Enum.Parse<ReleaseProblem>(expected)], Run());
    }

    [Fact]
    public void UnreadableBadgingFails()
    {
        _badging = string.Empty;

        Assert.Equal([ReleaseProblem.BadgingUnreadable], Run());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n")]
    public void NoReleaseNotesFail(string notes)
    {
        Assert.Equal([ReleaseProblem.NoReleaseNotes], Run(notes));
    }

    private IReadOnlyList<ReleaseProblem> Run(string notes = NOTES)
    {
        return ReleaseCheck.Run(new ReleaseDraft(_folder, VERSION, 13, notes), ApkBadging.Parse(_badging), ApkSigners.Parse(_signers), CERTIFICATE);
    }
}
