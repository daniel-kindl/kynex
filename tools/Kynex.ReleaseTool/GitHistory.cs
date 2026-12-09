using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Kynex.ReleaseTool;

/// <summary>Reads the release tags and the commits since a tag from a local git repository.</summary>
/// <param name="folder">The folder of the repository.</param>
internal sealed class GitHistory(string folder)
{
    /// <summary>Lists the vX.Y.Z tags that HEAD contains.</summary>
    /// <returns>The tag names.</returns>
    /// <exception cref="InvalidOperationException">git failed.</exception>
    public IReadOnlyList<string> MergedReleaseTags()
    {
        return Lines(Run("tag", "--list", "v*.*.*", "--merged", "HEAD"));
    }

    /// <summary>Lists each vX.Y.Z tag of the repository.</summary>
    /// <returns>The tag names.</returns>
    /// <exception cref="InvalidOperationException">git failed.</exception>
    public IReadOnlyList<string> AllReleaseTags()
    {
        return Lines(Run("tag", "--list", "v*.*.*"));
    }

    /// <summary>Lists the commits after a tag, oldest first.</summary>
    /// <param name="tag">The tag, or null for each commit of HEAD.</param>
    /// <returns>The commits.</returns>
    /// <exception cref="InvalidOperationException">git failed.</exception>
    public IReadOnlyList<ReleaseCommit> CommitsSince(string? tag)
    {
        string output = Run("log", "--reverse", "--format=%s%x00%b%x00", tag is null ? "HEAD" : tag + "..HEAD");
        string[] parts = output.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\0');
        List<ReleaseCommit> commits = [];
        for (int index = 0; index + 1 < parts.Length; index += 2)
        {
            string title = parts[index].Trim('\n');
            if (title.Length != 0)
            {
                commits.Add(new ReleaseCommit(title, parts[index + 1].Trim('\n')));
            }
        }

        return commits;
    }

    private static string[] Lines(string output)
    {
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private string Run(params string[] arguments)
    {
        using Process process = new();
        process.StartInfo.FileName = "git";
        process.StartInfo.WorkingDirectory = folder;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.StandardOutputEncoding = Encoding.UTF8;
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        try
        {
            _ = process.Start();
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException("git is not available.", exception);
        }

        System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : throw new InvalidOperationException("git failed: " + error.Result.Trim());
    }
}
