using System;
using System.IO;

namespace Kynex.App.Tests.Support;

/// <summary>Finds the files of the repository from the test output folder.</summary>
internal static class RepositoryFiles
{
    public static string AppSource => Path.Combine(Root, "src", "Kynex.App");

    private static string Root
    {
        get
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
}
