using System;
using System.Collections.Generic;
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
        "  check --folder <draft folder> --tag <tag> --notes <file> --badging <file> --signers <file> [pins]",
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

        Console.Out.WriteLine("sequence=" + plan.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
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

        Console.Out.WriteLine("passed: the draft release is complete");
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
        return long.Parse(Required(options, name), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture);
    }
}
