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
    public Task LaunchShowsHomeAtOnceAndTheViewShowsIt()
    {
        return Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);

            app.Launch();
            Control view = app.CreateView();
            Window window = new() { Width = UiTree.NARROW, Height = 640, Content = view };
            window.Show();
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = Assert.IsType<HomeViewModel>(((ShellViewModel)view.DataContext!).Navigator.Current);
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
        });
    }
}
