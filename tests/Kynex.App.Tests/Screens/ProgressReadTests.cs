using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-039: Progress reads only the workouts of its period and of the selected exercise. A choice that needs other
/// workouts reads again. A failed read shows a status, and when two choices come fast, the last one shows.
/// </summary>
public sealed class ProgressReadTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task OpeningProgressReadsThePeriodAndTheWorkoutsOfTheSelectedExerciseButNotAllWorkouts()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2);

        _workspace.Sessions.Reads.Clear();
        ProgressViewModel progress = await ShowProgressAsync();

        Assert.False(progress.IsEmpty);
        Assert.NotEmpty(progress.Records);
        Assert.Contains("list-progress-period", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.Contains("list-progress-exercise", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.DoesNotContain("list-progress", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.DoesNotContain("list-completed", _workspace.Sessions.Reads, StringComparer.Ordinal);
    }

    [Fact]
    public async Task AFailedReadOfAPeriodShowsTheReadStatusAndKeepsTheShownPeriod()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ProgressViewModel progress = await ShowProgressAsync();
        _ = _workspace.Sessions.FailedReads.Add("list-progress");

        await progress.Periods[2].SelectCommand.ExecuteAsync();

        Assert.True(progress.HasStatus);
        Assert.False(progress.IsEmpty);
        Assert.True(progress.Periods[0].IsSelected);
        Assert.False(progress.Periods[2].IsSelected);
    }

    [Fact]
    public async Task AFailedReadOfTheRecordsShowsTheReadStatusAndNoRecord()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _ = _workspace.Sessions.FailedReads.Add("list-progress-exercise");

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.True(progress.HasStatus);
        Assert.Empty(progress.Records);
        Assert.False(progress.IsEmpty);
    }

    [Fact]
    public async Task WhenAnOlderReadEndsAfterANewerOneTheNewerChoiceStays()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(60));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(40));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.StartsWith("1 ", progress.SummaryText, StringComparison.Ordinal);
        TaskCompletionSource release = new();
        _workspace.Sessions.HeldReads.Add("list-progress", release.Task);

        Task all = progress.Periods[2].SelectCommand.ExecuteAsync();
        await progress.Periods[1].SelectCommand.ExecuteAsync();
        Assert.StartsWith("2 ", progress.SummaryText, StringComparison.Ordinal);
        release.SetResult();
        await all.ConfigureAwait(true);

        Assert.True(progress.Periods[1].IsSelected);
        Assert.False(progress.Periods[2].IsSelected);
        Assert.StartsWith("2 ", progress.SummaryText, StringComparison.Ordinal);
    }

    private async Task<ProgressViewModel> ShowProgressAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(false);
        return Assert.IsType<ProgressViewModel>(_navigator.Current);
    }
}
