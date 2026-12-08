using System.Windows;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>A read-only view of one transformation result, highlighted to suit its output method.</summary>
internal sealed partial class OutputView : System.Windows.Controls.UserControl
{
    /// <summary>Initializes the view.</summary>
    public OutputView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is OutputViewModel output)
        {
            Viewer.SyntaxHighlighting = Highlighting.ByName(output.HighlightingName);
            Viewer.Text = output.Text;
        }
        else
        {
            Viewer.Text = string.Empty;
        }
    }
}
