using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace Kynex.Core.Tests;

/// <summary>
/// AC-037: the portable core must not depend on Android, Avalonia,
/// Health Connect or database implementation assemblies.
/// </summary>
public sealed class PortableDependencyTests
{
    private static readonly string[] AllowedReferencePrefixes =
    [
        "System",
        "netstandard",
        "mscorlib",
    ];

    private static readonly string[] ForbiddenPackagePrefixes =
    [
        "Avalonia",
        "Xamarin.",
        "Mono.Android",
        "Java.Interop",
        "Microsoft.Maui",
        "Microsoft.Data.Sqlite",
        "Microsoft.EntityFrameworkCore",
        "SQLitePCLRaw",
        "sqlite-net",
        "HealthConnect",
    ];

    [Fact]
    public void CoreReferencesOnlyBaseClassLibraryAssemblies()
    {
        Assembly core = Assembly.Load(new AssemblyName("Kynex.Core"));

        string[] disallowed = [.. core.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => !AllowedReferencePrefixes.Any(prefix => IsPrefixOf(prefix, name)))];

        Assert.Empty(disallowed);
    }

    [Fact]
    public void CoreLockFileHasNoPlatformOrDatabasePackages()
    {
        string lockFile = Path.Combine(FindRepositoryRoot(), "src", "Kynex.Core", "packages.lock.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(lockFile));

        string[] forbidden = [.. document.RootElement.GetProperty("dependencies")
            .EnumerateObject()
            .SelectMany(framework => framework.Value.EnumerateObject())
            .Select(package => package.Name)
            .Where(name => ForbiddenPackagePrefixes.Any(
                prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

        Assert.Empty(forbidden);
    }

    private static bool IsPrefixOf(string prefix, string name)
    {
        return name.Equals(prefix, StringComparison.Ordinal)
            || name.StartsWith(prefix + ".", StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Kynex.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Kynex.slnx was not found above the test output folder.");
    }
}
