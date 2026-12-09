using System;
using System.IO;
using System.Text;
using System.Text.Json;
using Kynex.Core.Updates;

namespace Kynex.ReleaseTool;

/// <summary>
/// Writes the revocation ledger of a release (R-053, UPD-001 step 4). CI writes the canonical ledger bytes with this tool,
/// signs them with openssl and the metadata key, and wraps the bytes and the signature in the envelope with this tool. The
/// sequence is the sequence of the previous ledger plus 1, and the tool trusts that sequence only when the previous
/// envelope verifies with the pins.
/// </summary>
internal static class LedgerDraft
{
    private const int SCHEMA_VERSION = 1;

    /// <summary>Writes the canonical bytes of a new ledger.</summary>
    /// <param name="revocations">The reviewed revocations.</param>
    /// <param name="previousEnvelope">The previous signed envelope, or null when there is none.</param>
    /// <param name="issuedAt">The issue time, normally now.</param>
    /// <param name="trust">The pins.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The ledger bytes and the sequence, or the problem.</returns>
    public static LedgerPlan Create(Revocations revocations, byte[]? previousEnvelope, DateTimeOffset issuedAt, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(revocations);
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(verifier);
        long sequence = 1;
        if (previousEnvelope is not null)
        {
            RevocationLedger? previous = RevocationLedger.Read(previousEnvelope, trust, verifier).Value;
            if (previous is null)
            {
                return new LedgerPlan(Bytes: null, 0, ReleaseProblem.LedgerInvalid);
            }

            sequence = previous.Sequence + 1;
        }

        return new LedgerPlan(Write(revocations, sequence, issuedAt.ToUnixTimeSeconds(), trust.Repository), sequence, ReleaseProblem.None);
    }

    /// <summary>Wraps signed ledger bytes in the envelope, and checks that the updater accepts the envelope.</summary>
    /// <param name="ledger">The canonical ledger bytes.</param>
    /// <param name="signature">The raw 64-byte Ed25519 signature of the bytes.</param>
    /// <param name="trust">The pins.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The envelope bytes, or the problem.</returns>
    public static EnvelopePlan Envelope(byte[] ledger, byte[] signature, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(verifier);

        // Base64 has only ASCII letters, digits, "+", "/" and "=", so the envelope needs no escape. A JSON writer would
        // escape "+" as +, and the canonical reader refuses an escape.
        byte[] envelope = Encoding.ASCII.GetBytes("{\"ledger\":\"" + Convert.ToBase64String(ledger) + "\",\"signature\":\"" + Convert.ToBase64String(signature) + "\"}");
        return RevocationLedger.Read(envelope, trust, verifier).Value is null
            ? new EnvelopePlan(Bytes: null, ReleaseProblem.LedgerInvalid)
            : new EnvelopePlan(envelope, ReleaseProblem.None);
    }

    /// <summary>
    /// Writes the ledger with no whitespace and each key in ordinal order, as "jq -cSj ." does. The values are ASCII with
    /// no quote and no backslash, so the writer escapes nothing.
    /// </summary>
    /// <param name="revocations">The reviewed revocations.</param>
    /// <param name="sequence">The ledger sequence.</param>
    /// <param name="issuedAt">The issue time in Unix seconds.</param>
    /// <param name="repository">The canonical repository.</param>
    /// <returns>The ledger bytes.</returns>
    private static byte[] Write(Revocations revocations, long sequence, long issuedAt, string repository)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter json = new(buffer))
        {
            json.WriteStartObject();
            json.WriteStartArray("apkSha256");
            foreach (string hash in revocations.ApkSha256)
            {
                json.WriteStringValue(hash);
            }

            json.WriteEndArray();
            json.WriteNumber("issuedAt", issuedAt);
            json.WriteString("repository", repository);
            json.WriteNumber("schemaVersion", SCHEMA_VERSION);
            json.WriteNumber("sequence", sequence);
            json.WriteStartArray("versions");
            foreach (string version in revocations.Versions)
            {
                json.WriteStringValue(version);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }
}
