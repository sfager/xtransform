using System.Threading;
using System.Windows;
using System.Windows.Controls;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

// The Debug tab of the real window, bound to a real view model.
[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class DebugTabViewTests
{
    [SetUp]
    public void SetUp() => _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

    [Test]
    public void DebugTab_WithBreakpointsAndWatches_ListsThem()
    {
        // Arrange
        MainViewModel main = new MainViewModel(
            new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), new FakeWorkScheduler()), new TransformService(), new FakeXPathService());
        main.NewXsltCommand.Execute(null);
        XsltDocumentViewModel stylesheet = (XsltDocumentViewModel)main.ActiveDocument!;
        stylesheet.Text = "<a>\n<b/>\n<c/>\n</a>";
        MainWindow window = new MainWindow { DataContext = main, Width = 900, Height = 700 };

        // Act
        stylesheet.ToggleBreakpoint(2);
        stylesheet.ToggleBreakpoint(3);
        stylesheet.SetCondition(3, "position() = 2");
        main.Debug.NewWatch = "count(//b)";
        main.Debug.AddWatchCommand.Execute(null);
        window.Show();
        window.UpdateLayout();
        DataGrid grid = (DataGrid)window.FindName("BreakpointGrid");
        ListView watches = (ListView)window.FindName("WatchList");
        TextBox box = (TextBox)window.FindName("NewWatchBox");

        // Assert
        Assert.That(grid.Items, Has.Count.EqualTo(2));
        Assert.That(watches.Items, Has.Count.EqualTo(1));
        Assert.That(box.Text, Is.Empty);
        window.Close();
    }
}
