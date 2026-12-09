using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;

namespace Kynex.ReleaseTool;

/// <summary>
/// The release tool of the release workflow. It prints one line for each result, with a category and no key material.
/// Exit code 0 means pass, 1 means a refused release, and 2 means wrong arguments.
/// </summary>
internal static class Program
{
    private const int PASSED = 0;
    private const int REFUSED = 1;
    private const int USAGE = 2;

    private static readonly string[] UsageLines =
    [
        "Usage:",
        "  next --version <x.y.z> --version-code <n> [--previous-manifest <file> --previous-signature <file>] [pins]",
        "  manifest --apk <file> --badging <file> --signers <file> --version <x.y.z> --version-code <n> --sequence <n> --out <file> [pins]",
        "  check --folder <release folder> --tag <tag> --notes <file> --badging <file> --signers <file> [pins]",
        "  prepare --csproj <file> --changelog <file> --bump <auto|patch|minor|major> --notes <file> --version-file <file>",
        "  ledger --revocations <file> [--previous <envelope>] [--issued-at <unix seconds>] --out <file> [pins]",
        "  envelope --ledger <file> --signature <file> --out <file> [pins]",
        "Pins of a dry run: --public-key <base64> --certificate <sha256>. With no pins, the tool uses the production pins.",
    ];

    /// <summary>Runs one command.</summary>
    /// <param name="args">The command and its options.</param>
    /// <returns>The exit code.</returns>
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
            {
                return Usage("No command.");
            }

            Dictionary<string, string> options = Options(args[1..]);
            if (string.Equals(args[0], "prepare", StringComparison.Ordinal))
            {
                return Prepare(options);
            }

            UpdateTrust trust = ReleaseTrust.From(Optional(options, "--public-key"), Optional(options, "--certificate"));
            if (!trust.IsConfigured)
            {
                Console.Out.WriteLine("problem: the production metadata key and APK certificate are not pinned in UpdateTrust.Production");
                return REFUSED;
            }

            return args[0] switch
            {
                "next" => Next(options, trust),
                "manifest" => Manifest(options, trust),
                "check" => Check(options, trust),
                "ledger" => Ledger(options, trust),
                "envelope" => Envelope(options, trust),
                _ => Usage("Unknown command."),
            };
        }
        catch (ArgumentException exception)
        {
            return Usage(exception.Message);
        }
        catch (FormatException exception)
        {
            return Usage(exception.Message);
        }
        catch (IOException exception)
        {
            return Usage(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Usage(exception.Message);
        }
    }

    private static int Prepare(Dictionary<string, string> options)
    {
        string csproj = Required(options, "--csproj");
        string changelog = Required(options, "--changelog");
        VersionBump bump = ReleasePrepare.ParseBump(Required(options, "--bump"));
        GitHistory git = new(Environment.CurrentDirectory);
        IReadOnlyList<string> merged = git.MergedReleaseTags();
        AppVersion? latest = ReleasePrepare.LatestRelease(merged);
        PrepareRequest request = new(
            File.ReadAllText(csproj),
            File.ReadAllText(changelog),
            merged,
            git.AllReleaseTags(),
            git.CommitsSince(latest is null ? null : "v" + latest),
            bump);
        PreparePlan plan = ReleasePrepare.Run(request);
        if (plan.Release is not { } release)
        {
            return Refused([plan.Problem]);
        }

        File.WriteAllText(csproj, release.Csproj);
        File.WriteAllText(changelog, release.Changelog);
        File.WriteAllText(Required(options, "--notes"), release.Notes + "\n");
        File.WriteAllText(Required(options, "--version-file"), release.Version.ToString());
        Console.Out.WriteLine("version=" + release.Version);
        Console.Out.WriteLine("version_code=" + release.VersionCode.ToString(CultureInfo.InvariantCulture));
        Console.Out.WriteLine("previous_tag=" + release.PreviousTag);
        return PASSED;
    }

    private static int Ledger(Dictionary<string, string> options, UpdateTrust trust)
    {
        Revocations? revocations = Revocations.Parse(File.ReadAllBytes(Required(options, "--revocations")));
        if (revocations is null)
        {
            return Refused([ReleaseProblem.RevocationsInvalid]);
        }

        string? previous = Optional(options, "--previous");
        string? issuedAt = Optional(options, "--issued-at");
        DateTimeOffset now = issuedAt is null ? DateTimeOffset.UtcNow : DateTimeOffset.FromUnixTimeSeconds(long.Parse(issuedAt, NumberStyles.None, CultureInfo.InvariantCulture));
        LedgerPlan plan = LedgerDraft.Create(revocations, previous is null ? null : File.ReadAllBytes(previous), now, trust, new Ed25519MetadataVerifier());
        if (plan.Bytes is null)
        {
            return Refused([plan.Problem]);
        }

        File.WriteAllBytes(Required(options, "--out"), plan.Bytes);
        Console.Out.WriteLine("sequence=" + plan.Sequence.ToString(CultureInfo.InvariantCulture));
        return PASSED;
    }

    private static int Envelope(Dictionary<string, string> options, UpdateTrust trust)
    {
        EnvelopePlan plan = LedgerDraft.Envelope(
            File.ReadAllBytes(Required(options, "--ledger")),
            File.ReadAllBytes(Required(options, "--signature")),
            trust,
            new Ed25519MetadataVerifier());
        if (plan.Bytes is null)
        {
            return Refused([plan.Problem]);
        }

        File.WriteAllBytes(Required(options, "--out"), plan.Bytes);
        Console.Out.WriteLine("passed: the signed ledger verifies");
        return PASSED;
    }

    private static int Next(Dictionary<string, string> options, UpdateTrust trust)
    {
        string? manifest = Optional(options, "--previous-manifest");
        string? signature = Optional(options, "--previous-signature");
        if ((manifest is null) != (signature is null))
        {
            throw new ArgumentException("Give both the previous manifest and its signature, or neither.", nameof(options));
        }

        PreviousRelease? previous = manifest is null ? null : new PreviousRelease(File.ReadAllBytes(manifest), File.ReadAllBytes(signature!));
        NextPlan plan = NextRelease.Plan(Required(options, "--version"), Number(options, "--version-code"), previous, trust, new Ed25519MetadataVerifier());
        if (plan.Problem != ReleaseProblem.None)
        {
            return Refused([plan.Problem]);
        }

        Console.Out.WriteLine("sequence=" + plan.Sequence.ToString(CultureInfo.InvariantCulture));
        return PASSED;
    }

    private static int Manifest(Dictionary<string, string> options, UpdateTrust trust)
    {
        ReleaseInput input = new(Required(options, "--version"), Number(options, "--version-code"), Number(options, "--sequence"));
        ManifestDraft draft = ReleaseManifest.Create(
            ApkFile.Read(Required(options, "--apk")),
            ApkBadging.Parse(File.ReadAllText(Required(options, "--badging"))),
            ApkSigners.Parse(File.ReadAllText(Required(options, "--signers"))),
            input,
            trust);
        if (draft.Bytes is null)
        {
            return Refused(draft.Problems);
        }

        File.WriteAllBytes(Required(options, "--out"), draft.Bytes);
        Console.Out.WriteLine("passed: manifest source written");
        return PASSED;
    }

    private static int Check(Dictionary<string, string> options, UpdateTrust trust)
    {
        ReleaseDraft draft = new(Required(options, "--folder"), Required(options, "--tag"), File.ReadAllText(Required(options, "--notes")));
        IReadOnlyList<ReleaseProblem> problems = ReleaseCheck.Run(
            draft,
            ApkBadging.Parse(File.ReadAllText(Required(options, "--badging"))),
            ApkSigners.Parse(File.ReadAllText(Required(options, "--signers"))),
            trust,
            new Ed25519MetadataVerifier());
        if (problems.Count != 0)
        {
            return Refused(problems);
        }

        Console.Out.WriteLine("passed: the release is complete");
        return PASSED;
    }

    private static int Refused(IEnumerable<ReleaseProblem> problems)
    {
        foreach (ReleaseProblem problem in problems)
        {
            Console.Out.WriteLine("problem: " + problem.ToString());
        }

        return REFUSED;
    }

    private static int Usage(string message)
    {
        Console.Error.WriteLine(message);
        foreach (string line in UsageLines)
        {
            Console.Error.WriteLine(line);
        }
        return USAGE;
    }

    private static Dictionary<string, string> Options(string[] args)
    {
        if (args.Length % 2 != 0)
        {
            throw new ArgumentException("Each option needs a value.", nameof(args));
        }

        Dictionary<string, string> options = [with(StringComparer.Ordinal)];
        for (int index = 0; index < args.Length; index += 2)
        {
            if (!args[index].StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(args[index], args[index + 1]))
            {
                throw new ArgumentException("Each option starts with -- and comes once.", nameof(args));
            }
        }

        return options;
    }

    private static string Required(Dictionary<string, string> options, string name)
    {
        return Optional(options, name) ?? throw new ArgumentException("The option " + name + " is missing.", nameof(options));
    }

    private static string? Optional(Dictionary<string, string> options, string name)
    {
        return options.TryGetValue(name, out string? value) ? value : null;
    }

    private static long Number(Dictionary<string, string> options, string name)
    {
        return long.Parse(Required(options, name), NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
