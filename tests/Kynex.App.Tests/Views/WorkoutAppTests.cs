using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

public sealed class WorkoutAppTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task AViewBeforeTheStartIsRefused()
    {
        return Ui.RunAsync(() =>
        {
            WorkoutApp app = new(_workspace.Services);

            _ = Assert.Throws<InvalidOperationException>(app.CreateView);
        });
    }

    [Fact]
    public Task LaunchShowsTrainAtOnceAndTheViewShowsIt()
    {
        return Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);

            app.Launch();
            Control view = app.CreateView();
            Window window = new() { Width = UiTree.NARROW, Height = 640, Content = view };
            window.Show();
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = Assert.IsType<TrainViewModel>(((ShellViewModel)view.DataContext!).Navigator.Current);
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
        });
    }

    [Fact]
    public Task TheFinishOfTheNotificationOpensTheWorkoutWithTheFinishQuestion()
    {
        return Ui.RunAsync(async () =>
        {
            Guid sessionId = (await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
            WorkoutApp app = new(_workspace.Services);
            await app.StartAsync().ConfigureAwait(true);
            Control view = app.CreateView();

            await app.ShowFinishAsync().ConfigureAwait(true);

            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(((ShellViewModel)view.DataContext!).Navigator.Current);
            Assert.Equal(sessionId, active.SessionId);
            Assert.NotNull(active.Confirmation);
            Assert.False(active.Confirmation.IsDestructive);
            Assert.True(active.IsActive);
        });
    }

    [Fact]
    public Task TheFinishOfTheNotificationAsksOnTheWorkoutThatShowsAndKeepsItsState()
    {
        return Ui.RunAsync(async () =>
        {
            Guid sessionId = (await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
            WorkoutApp app = new(_workspace.Services);
            await app.StartAsync().ConfigureAwait(true);
            Control view = app.CreateView();
            Navigator navigator = ((ShellViewModel)view.DataContext!).Navigator;
            await navigator.ShowActiveAsync(sessionId).ConfigureAwait(true);
            ActiveWorkoutViewModel shown = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);

            await app.ShowFinishAsync().ConfigureAwait(true);

            Assert.Same(shown, navigator.Current);
            Assert.NotNull(shown.Confirmation);
            Assert.False(shown.Confirmation.IsDestructive);
        });
    }

    [Fact]
    public Task TheFinishOfTheNotificationWithNoOpenWorkoutShowsTrain()
    {
        return Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            await app.StartAsync().ConfigureAwait(true);
            Control view = app.CreateView();

            await app.ShowFinishAsync().ConfigureAwait(true);

            _ = Assert.IsType<TrainViewModel>(((ShellViewModel)view.DataContext!).Navigator.Current);
        });
    }
}
