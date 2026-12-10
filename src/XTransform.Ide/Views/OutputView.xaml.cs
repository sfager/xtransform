using System.ComponentModel;
using System.Windows;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>A read-only view of one transformation result: highlighted text, and for HTML results a rendered preview.</summary>
internal sealed partial class OutputView : System.Windows.Controls.UserControl
{
    private OutputViewModel? _output;
    private bool _updating;

    /// <summary>Initializes the view.</summary>
    public OutputView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Preview.Unavailable += (_, _) => _output?.ViewMode = OutputViewMode.Source;
        Loaded += (_, _) => ShowMode();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_output is not null)
        {
            _output.PropertyChanged -= OnOutputChanged;
        }

        _output = e.NewValue as OutputViewModel;
        if (_output is null)
        {
            Viewer.Text = string.Empty;
            ModeBar.Visibility = Visibility.Collapsed;
            return;
        }

        Viewer.SyntaxHighlighting = Highlighting.ByName(_output.HighlightingName);
        Viewer.Text = _output.Text;
        ModeBar.Visibility = _output.CanPreview ? Visibility.Visible : Visibility.Collapsed;
        _output.PropertyChanged += OnOutputChanged;
        ShowMode();
    }

    private void OnOutputChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(OutputViewModel.ViewMode) or nameof(OutputViewModel.AllowLocalFiles))
        {
            ShowMode();
        }
    }

    private void ShowMode()
    {
        bool preview = _output is { CanPreview: true, ViewMode: OutputViewMode.Preview };
        _updating = true;
        try
        {
            PreviewButton.IsChecked = preview;
            SourceButton.IsChecked = !preview;
            LocalFilesBox.IsChecked = _output?.AllowLocalFiles ?? true;
        }
        finally
        {
            _updating = false;
        }

        LocalFilesBox.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
        Preview.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
        Viewer.Visibility = preview ? Visibility.Collapsed : Visibility.Visible;
        if (preview && _output is not null)
        {
            _ = Preview.ShowAsync(_output.Text, _output.AllowLocalFiles ? _output.LocalFolders : null);
        }
    }

    private void OnLocalFilesChanged(object sender, RoutedEventArgs e)
    {
        if (!_updating && _output is not null)
        {
            _output.ChooseLocalFiles(LocalFilesBox.IsChecked == true);
        }
    }

    private void OnSourceChecked(object sender, RoutedEventArgs e) => SetMode(OutputViewMode.Source);

    private void OnPreviewChecked(object sender, RoutedEventArgs e) => SetMode(OutputViewMode.Preview);

    private void SetMode(OutputViewMode mode)
    {
        if (!_updating && _output is not null)
        {
            _output.ChooseViewMode(mode);
        }
    }
}
