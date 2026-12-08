using System.Windows;
using XTransform.Ide.Services;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide;

/// <summary>The application. Composes the object graph by hand: services, then view models, then the main window.</summary>
internal sealed partial class App : Application
{
    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DocumentServices documentServices = new DocumentServices(new XmlChecker(), new BackgroundWorkScheduler());
        MainViewModel viewModel = new MainViewModel(new FileService(), new WpfFileDialogService(), new WpfMessageService(), documentServices, new TransformService(), new XPathService());
        Views.MainWindow window = new Views.MainWindow { DataContext = viewModel };
        window.Show();
    }
}
