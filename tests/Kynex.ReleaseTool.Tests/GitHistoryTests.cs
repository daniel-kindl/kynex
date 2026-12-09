using System;
using System.Diagnostics;
using System.IO;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>The prepare command reads the release tags and the commits since the latest tag from git.</summary>
public sealed class GitHistoryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-git-history-").FullName;

    public GitHistoryTests()
    {
        Git("init", "--quiet", "--initial-branch=main");
        Commit("feat(core): add sets");
        Commit("fix(core): keep sets", "BREAKING CHANGE: the old sets are gone.");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void WithNoTagEachCommitCountsOldestFirst()
    {
        GitHistory history = new(_folder);

        Assert.Empty(history.MergedReleaseTags());
        Assert.Equal(
            [new ReleaseCommit("feat(core): add sets", string.Empty), new ReleaseCommit("fix(core): keep sets", "BREAKING CHANGE: the old sets are gone.")],
            history.CommitsSince(tag: null));
    }

    [Fact]
    public void OnlyTheCommitsAfterTheTagCount()
    {
        Git("tag", "v0.2.0");
        Commit("docs: say more");
        Git("tag", "not-a-release");
        GitHistory history = new(_folder);

        Assert.Equal(["v0.2.0"], history.MergedReleaseTags());
        Assert.Equal([new ReleaseCommit("docs: say more", string.Empty)], history.CommitsSince("v0.2.0"));
    }

    [Fact]
    public void ATagOnAnotherBranchIsNotMergedButExists()
    {
        Git("checkout", "--quiet", "-b", "side");
        Commit("fix: side work");
        Git("tag", "v0.3.0");
        Git("checkout", "--quiet", "main");
        GitHistory history = new(_folder);

        Assert.Empty(history.MergedReleaseTags());
        Assert.Equal(["v0.3.0"], history.AllReleaseTags());
    }

    private void Commit(string title, string? body = null)
    {
        if (body is null)
        {
            Git("-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--quiet", "--allow-empty", "-m", title);
        }
        else
        {
            Git("-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--quiet", "--allow-empty", "-m", title, "-m", body);
        }
    }

    private void Git(params string[] arguments)
    {
        using Process process = new();
        process.StartInfo.FileName = "git";
        process.StartInfo.WorkingDirectory = _folder;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        process.StartInfo.Environment["GIT_CONFIG_GLOBAL"] = "/dev/null";
        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        _ = process.Start();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, error);
    }
}
