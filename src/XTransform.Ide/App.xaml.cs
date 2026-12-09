using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using XTransform.Ide.Services;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide;

/// <summary>The application. Composes the object graph by hand: services, then view models, then the main window.</summary>
internal sealed partial class App : Application
{
    private readonly ErrorLog _errorLog = new ErrorLog(ErrorLog.DefaultPath);

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Anything not caught where it happened ends up in the log, so a report can include it.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _errorLog.Write("AppDomain", args.ExceptionObject as Exception ?? new InvalidOperationException(args.ExceptionObject?.ToString()));
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _errorLog.Write("Task", args.Exception);
            args.SetObserved();
        };

        JsonSettingsService settings = new JsonSettingsService(JsonSettingsService.DefaultPath);
        DocumentServices documentServices = new DocumentServices(new XmlChecker(), new BackgroundWorkScheduler(), new XmlValidator());
        MainViewModel viewModel = new MainViewModel(new FileService(), new WpfFileDialogService(), new WpfMessageService(), documentServices, new TransformService(), new XPathService());
        AppSettings saved = settings.Load();
        viewModel.ApplySettings(saved);

        Views.MainWindow window = new Views.MainWindow { DataContext = viewModel };
        window.ApplyPlacement(saved.Window);
        window.Closed += (_, _) =>
        {
            AppSettings current = viewModel.CaptureSettings();
            current.Window = window.CapturePlacement();
            settings.Save(current);
        };
        window.Show();

        // Files named on the command line (an option such as "--x" is not a file).
        viewModel.OpenFiles(e.Args.Where(a => !a.StartsWith('-')));
    }

    // A bug in the IDE should not take the user's open documents with it: report it, say where the log is, and carry on.
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        bool logged = _errorLog.Write("UI", e.Exception);
        MessageBox.Show(
            "Something went wrong: " + e.Exception.Message + Environment.NewLine + Environment.NewLine
            + (logged ? "Details were written to " + _errorLog.FilePath + "." : "The details could not be written to a log.")
            + Environment.NewLine + "Save your work soon; if problems continue, restart the IDE.",
            "XTransform IDE",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
