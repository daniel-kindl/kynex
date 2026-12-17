using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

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
        "  prepare --csproj <file> --changelog <file> --bump <auto|patch|minor|major> --notes <file> --version-file <file>",
        "  check --folder <release folder> --version <x.y.z> --version-code <n> --notes <file> --badging <file> --signers <file> [--certificate <sha256>]",
        "Without --certificate, check uses the production signing certificate. A dry run gives its own test certificate.",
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
            return args[0] switch
            {
                "prepare" => Prepare(options),
                "check" => Check(options),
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

    private static int Check(Dictionary<string, string> options)
    {
        ReleaseDraft draft = new(Required(options, "--folder"), Required(options, "--version"), Number(options, "--version-code"), File.ReadAllText(Required(options, "--notes")));
        IReadOnlyList<ReleaseProblem> problems = ReleaseCheck.Run(
            draft,
            ApkBadging.Parse(File.ReadAllText(Required(options, "--badging"))),
            ApkSigners.Parse(File.ReadAllText(Required(options, "--signers"))),
            Optional(options, "--certificate") ?? ReleaseIdentity.CERTIFICATE_SHA256);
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
