using System;
using System.IO;
using System.Text;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Tests.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>
/// The revocation ledger of each release (R-053): CI writes the canonical ledger bytes from the reviewed source
/// release/revocations.json, raises the sequence of the verified previous ledger by one, signs the bytes, and wraps them
/// in the envelope that the updater and the release check accept.
/// </summary>
public sealed class LedgerDraftTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
    private static readonly string Hash = new('a', 64);

    private readonly Ed25519TestSigner _signer = new();
    private readonly Ed25519MetadataVerifier _verifier = new();

    [Fact]
    public void WithNoPreviousLedgerTheSequenceIsOne()
    {
        LedgerPlan plan = LedgerDraft.Create(Revocations.Empty, previousEnvelope: null, Now, _signer.Trust, _verifier);

        Assert.Equal(ReleaseProblem.None, plan.Problem);
        Assert.Equal(1, plan.Sequence);
    }

    [Fact]
    public void TheSequenceIsThePreviousSequencePlusOne()
    {
        byte[] previous = _signer.SignedEnvelope(new LedgerFields(41, Now.AddDays(-20)));

        LedgerPlan plan = LedgerDraft.Create(Revocations.Empty, previous, Now, _signer.Trust, _verifier);

        Assert.Equal(ReleaseProblem.None, plan.Problem);
        Assert.Equal(42, plan.Sequence);
    }

    [Fact]
    public void APreviousLedgerWithAnotherKeyIsRefused()
    {
        byte[] previous = new Ed25519TestSigner().SignedEnvelope(new LedgerFields(41, Now.AddDays(-20)));

        LedgerPlan plan = LedgerDraft.Create(Revocations.Empty, previous, Now, _signer.Trust, _verifier);

        Assert.Equal(ReleaseProblem.LedgerInvalid, plan.Problem);
        Assert.Null(plan.Bytes);
    }

    [Fact]
    public void APreviousLedgerWithAChangedByteIsRefused()
    {
        byte[] previous = _signer.SignedEnvelope(new LedgerFields(41, Now.AddDays(-20)));
        previous[^3] ^= 0x01;

        Assert.Equal(ReleaseProblem.LedgerInvalid, LedgerDraft.Create(Revocations.Empty, previous, Now, _signer.Trust, _verifier).Problem);
    }

    [Fact]
    public void TheLedgerBytesAreCanonicalAndCarryTheSource()
    {
        Revocations revocations = Revocations.Parse(Encoding.UTF8.GetBytes("{\n  \"apkSha256\": [\"" + Hash + "\"],\n  \"versions\": [\"0.2.0\", \"0.1.1\"]\n}\n"))!;

        LedgerPlan plan = LedgerDraft.Create(revocations, previousEnvelope: null, Now, _signer.Trust, _verifier);

        Assert.Equal(
            "{\"apkSha256\":[\"" + Hash + "\"],\"issuedAt\":" + Now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ",\"repository\":\"daniel-kindl/kynex\",\"schemaVersion\":1,\"sequence\":1,\"versions\":[\"0.2.0\",\"0.1.1\"]}",
            Encoding.ASCII.GetString(plan.Bytes!));
        Assert.Equal(MetadataFixtures.Ledger(new LedgerFields(1, Now) { ApkSha256 = [Hash], Versions = ["0.2.0", "0.1.1"] }), plan.Bytes);
    }

    [Fact]
    public void TheSignedEnvelopeReadsAsTheLedger()
    {
        Revocations revocations = Revocations.Parse(Encoding.UTF8.GetBytes(/*lang=json*/ """{"apkSha256":[],"versions":["0.1.1"]}"""))!;
        byte[] previous = _signer.SignedEnvelope(new LedgerFields(6, Now.AddDays(-3)));
        byte[] ledger = LedgerDraft.Create(revocations, previous, Now, _signer.Trust, _verifier).Bytes!;

        EnvelopePlan envelope = LedgerDraft.Envelope(ledger, _signer.Sign(ledger), _signer.Trust, _verifier);

        Assert.Equal(ReleaseProblem.None, envelope.Problem);
        Assert.Equal(MetadataFixtures.Envelope(ledger, _signer.Sign(ledger)), envelope.Bytes);
        RevocationLedger read = RevocationLedger.Read(envelope.Bytes, _signer.Trust, _verifier).Value!;
        Assert.Equal(7, read.Sequence);
        Assert.Equal(Now, read.IssuedAt);
        Assert.True(read.IsRevoked(ReleaseVersion.Parse("0.1.1")!, apkSha256: null));
        Assert.False(read.IsRevoked(ReleaseVersion.Parse("0.2.0")!, apkSha256: null));
    }

    [Fact]
    public void TheEnvelopeKeepsAPlusInTheBase64AndHasNoFinalNewline()
    {
        // About one signature in four has no plus in its base64, so a few new test keys give one with a plus.
        for (int attempt = 0; attempt < 100; attempt++)
        {
            Ed25519TestSigner signer = new();
            byte[] ledger = LedgerDraft.Create(Revocations.Empty, previousEnvelope: null, Now, signer.Trust, _verifier).Bytes!;
            byte[] signature = signer.Sign(ledger);
            if (!Convert.ToBase64String(signature).Contains('+', StringComparison.Ordinal))
            {
                continue;
            }

            EnvelopePlan envelope = LedgerDraft.Envelope(ledger, signature, signer.Trust, _verifier);

            string text = Encoding.ASCII.GetString(envelope.Bytes!);
            Assert.Contains("+", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\\u", text, StringComparison.Ordinal);
            Assert.EndsWith("}", text, StringComparison.Ordinal);
            Assert.NotNull(RevocationLedger.Read(envelope.Bytes, signer.Trust, _verifier).Value);
            return;
        }

        Assert.Fail("No test signature had a plus in its base64.");
    }

    [Fact]
    public void AnEnvelopeWithAWrongSignatureIsRefused()
    {
        byte[] ledger = LedgerDraft.Create(Revocations.Empty, previousEnvelope: null, Now, _signer.Trust, _verifier).Bytes!;

        EnvelopePlan envelope = LedgerDraft.Envelope(ledger, new Ed25519TestSigner().Sign(ledger), _signer.Trust, _verifier);

        Assert.Equal(ReleaseProblem.LedgerInvalid, envelope.Problem);
        Assert.Null(envelope.Bytes);
    }

    [Fact]
    public void TheReleaseCheckAcceptsTheNewLedger()
    {
        string folder = Directory.CreateTempSubdirectory("kynex-ledger-check-").FullName;
        try
        {
            byte[] apk = SyntheticApk.Bytes(4096);
            File.WriteAllBytes(Path.Combine(folder, "kynex-1.3.0.apk"), apk);
            byte[] manifest = MetadataFixtures.Manifest(SyntheticApk.Fields(apk, "1.3.0", 13, 5) with { ApkName = "kynex-1.3.0.apk" });
            File.WriteAllBytes(Path.Combine(folder, ReleaseCatalog.ManifestAssetName), manifest);
            File.WriteAllBytes(Path.Combine(folder, ReleaseCatalog.SignatureAssetName), _signer.Sign(manifest));
            byte[] ledger = LedgerDraft.Create(Revocations.Empty, previousEnvelope: null, DateTimeOffset.UtcNow, _signer.Trust, _verifier).Bytes!;
            File.WriteAllBytes(Path.Combine(folder, ReleaseCatalog.LedgerAssetName), LedgerDraft.Envelope(ledger, _signer.Sign(ledger), _signer.Trust, _verifier).Bytes!);

            Assert.Empty(ReleaseCheck.Run(
                new ReleaseDraft(folder, "v1.3.0", "Synthetic notes."),
                ApkBadging.Parse(ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0")),
                ApkSigners.Parse(ReleaseSamples.Signers(MetadataFixtures.CertificateSha256)),
                _signer.Trust,
                _verifier));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(/*lang=json*/ """{"apkSha256":[],"versions":[]}""")]
    [InlineData(/*lang=json*/ "{\n  \"versions\": [],\n  \"apkSha256\": []\n}\n")]
    public void AnEmptySourceReadsAsNoRevocation(string json)
    {
        Revocations revocations = Revocations.Parse(Encoding.UTF8.GetBytes(json))!;

        Assert.Empty(revocations.Versions);
        Assert.Empty(revocations.ApkSha256);
    }

    [Theory]
    [InlineData(/*lang=json*/ """{"versions":[]}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":[],"versions":[],"note":"x"}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":[],"versions":["1.2"]}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":[],"versions":["1.2.0-beta.1"]}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":[],"versions":["1.2.0","1.2.0"]}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":["ABC"],"versions":[]}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":[1],"versions":[]}""")]
    [InlineData(/*lang=json*/ """{"apkSha256":[],"versions":[],"versions":[]}""")]
    [InlineData(/*lang=json*/ "[]")]
    [InlineData("not json")]
    public void ASourceThatIsNotClearIsRefused(string json)
    {
        Assert.Null(Revocations.Parse(Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public void TheRepositorySourceReadsAsNoRevocation()
    {
        string path = Path.Combine(RepositoryRoot(), "release", "revocations.json");

        Revocations revocations = Revocations.Parse(File.ReadAllBytes(path))!;

        Assert.Empty(revocations.Versions);
        Assert.Empty(revocations.ApkSha256);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Kynex.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
