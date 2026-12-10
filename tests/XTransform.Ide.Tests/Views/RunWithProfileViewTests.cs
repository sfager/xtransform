using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class RunWithProfileViewTests
{
    [SetUp]
    public void SetUp() => _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

    private static (MainWindow Window, MainViewModel Main, FakeTransformService Service) Create()
    {
        FakeTransformService service = new FakeTransformService();
        MainViewModel main = new MainViewModel(
            new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), new FakeWorkScheduler()), service, new FakeXPathService());
        main.NewXmlCommand.Execute(null);
        main.ActiveDocument!.Text = "<a/>";
        main.NewXsltCommand.Execute(null);
        main.ActiveDocument!.Text = "<xsl:stylesheet/>";
        MainWindow window = new MainWindow { DataContext = main, Width = 900, Height = 700 };
        return (window, main, service);
    }

    [Test]
    public void KeyBinding_CtrlF5_IsBoundToTheProfiledRun()
    {
        // Arrange
        (MainWindow window, _, _) = Create();

        // Act
        KeyBinding? binding = window.InputBindings.OfType<KeyBinding>().SingleOrDefault(b => b.Key == Key.F5 && b.Modifiers == ModifierKeys.Control);

        // Assert
        Assert.That(binding, Is.Not.Null);
        Assert.That(System.Windows.Data.BindingOperations.GetBinding(binding!, InputBinding.CommandProperty)?.Path.Path, Is.EqualTo("Transform.RunProfiledCommand"));
    }

    [Test]
    public void ProfiledRun_ProducesAProfile_BringsTheProfileTabForward()
    {
        // Arrange
        (MainWindow window, MainViewModel main, FakeTransformService service) = Create();
        service.Result = FakeTransformService.Ok("<out/>") with
        {
            Profile = new ProfileReport(new[] { new ProfileEntry("t", false, null, 3, 1, 2, System.TimeSpan.FromMilliseconds(4), System.TimeSpan.FromMilliseconds(3)) }),
        };
        window.Show();
        window.UpdateLayout();
        TabControl tabs = (TabControl)window.FindName("ToolTabs");
        tabs.SelectedItem = window.FindName("DebugTab");

        // Act
        main.Transform.RunProfiledCommand.Execute(null);
        window.UpdateLayout();

        // Assert
        Assert.That(tabs.SelectedItem, Is.SameAs(window.FindName("ProfileTab")));
        window.Close();
    }
}
