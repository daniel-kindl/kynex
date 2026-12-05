using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

public sealed class StoreErrorViewTests
{
    [Fact]
    public Task AStoreThatDoesNotOpenShowsANamedErrorAndWhatToDo()
    {
        return Ui.RunAsync(() =>
        {
            Window window = new() { Width = UiTree.NARROW, Height = 640, Content = WorkoutApp.CreateStoreErrorView() };
            window.Show();
            UiTree.Settle();

            TextBlock title = UiTree.Find<TextBlock>(window, UiTree.Text("StoreErrorTitle"));
            Assert.Equal(1, Avalonia.Automation.AutomationProperties.GetHeadingLevel(title));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("StoreErrorText"));
        });
    }
}
