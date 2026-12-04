using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Xunit;

namespace Kynex.Core.Tests;

/// <summary>
/// AC-037: the portable core must not depend on Android, Avalonia,
/// Health Connect or database implementation assemblies.
/// </summary>
public sealed class PortableDependencyTests
{
    /// <summary>Build-time analyzers. They are private assets and add no runtime assembly.</summary>
    private static readonly string[] AllowedPackages =
    [
        "Meziantou.Analyzer",
        "Roslynator.Analyzers",
    ];

    [Fact]
    public void CoreReferencesOnlySharedFrameworkAssemblies()
    {
        Assembly core = Assembly.Load(new AssemblyName("Kynex.Core"));
        string frameworkDirectory = RuntimeEnvironment.GetRuntimeDirectory();

        string[] disallowed = [.. core.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => !File.Exists(Path.Combine(frameworkDirectory, name + ".dll")))];

        Assert.Empty(disallowed);
    }

    [Fact]
    public void CoreLockFileHasOnlyAllowedPackages()
    {
        string lockFile = Path.Combine(FindRepositoryRoot(), "src", "Kynex.Core", "packages.lock.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(lockFile));

        string[] disallowed = [.. document.RootElement.GetProperty("dependencies")
            .EnumerateObject()
            .SelectMany(framework => framework.Value.EnumerateObject())
            .Select(package => package.Name)
            .Where(name => !AllowedPackages.Contains(name, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

        Assert.Empty(disallowed);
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
