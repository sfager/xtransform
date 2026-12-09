using System.ComponentModel;
using System.Windows;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>A document's tab: the text editor, and for XML documents a switch to the table view of the same text.</summary>
internal sealed partial class DocumentView : System.Windows.Controls.UserControl
{
    private XmlDocumentViewModel? _xml;
    private bool _updating;

    /// <summary>Initializes the view.</summary>
    public DocumentView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_xml is not null)
        {
            _xml.PropertyChanged -= OnViewModelChanged;
        }

        _xml = e.NewValue as XmlDocumentViewModel;
        ModeBar.Visibility = _xml is null ? Visibility.Collapsed : Visibility.Visible;
        GridView.DataContext = _xml?.Grid;
        if (_xml is not null)
        {
            _xml.PropertyChanged += OnViewModelChanged;
        }

        ShowMode();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(XmlDocumentViewModel.ViewMode))
        {
            ShowMode();
        }
    }

    private void ShowMode()
    {
        bool grid = _xml?.ViewMode == DocumentViewMode.Grid;
        _updating = true;
        try
        {
            GridButton.IsChecked = grid;
            TextButton.IsChecked = !grid;
        }
        finally
        {
            _updating = false;
        }

        GridView.Visibility = grid ? Visibility.Visible : Visibility.Collapsed;
        TextView.Visibility = grid ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnTextChecked(object sender, RoutedEventArgs e) => SetMode(DocumentViewMode.Text);

    private void OnGridChecked(object sender, RoutedEventArgs e) => SetMode(DocumentViewMode.Grid);

    private void SetMode(DocumentViewMode mode)
    {
        if (!_updating && _xml is not null)
        {
            _xml.ViewMode = mode;
        }
    }
}
