using System;
using System.ComponentModel;
using System.Windows;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>The main window. All behaviour lives in <see cref="MainViewModel"/>; this only connects window events to it.</summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>Initializes the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel old)
        {
            old.ExitRequested -= OnExitRequested;
        }

        if (e.NewValue is MainViewModel current)
        {
            current.ExitRequested += OnExitRequested;
        }
    }

    // The view model has already dealt with unsaved documents, so closing now must not ask again.
    private void OnExitRequested(object? sender, EventArgs e)
    {
        Closing -= OnClosing;
        Close();
    }

    // A double-click is a view event, but what it means (go to the diagnostic) is the view model's command.
    private void OnDiagnosticDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && DiagnosticsList.SelectedItem is Services.DocumentDiagnostic diagnostic)
        {
            viewModel.GoToDiagnosticCommand.Execute(diagnostic);
        }
    }

    // Right-click selects the item first, so the menu acts on what is under the pointer.
    private void OnTreeItemRightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.TreeViewItem item)
        {
            item.IsSelected = true;
            e.Handled = true;
        }
    }

    private ViewModels.XmlNodeViewModel? NodeOf(object sender) =>
        XmlTree.SelectedItem as ViewModels.XmlNodeViewModel;

    private void OnCopyXPath(object sender, System.Windows.RoutedEventArgs e)
    {
        if (NodeOf(sender) is { Node: not null } node)
        {
            System.Windows.Clipboard.SetText(node.XPath);
        }
    }

    private void OnSendToXPath(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && NodeOf(sender) is { } node)
        {
            viewModel.SendToXPathCommand.Execute(node);
        }
    }

    private void OnResultDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && ResultList.SelectedItem is Services.XPathItem item)
        {
            viewModel.GoToXPathResultCommand.Execute(item);
        }
    }

    private void OnHistorySelected(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && sender is System.Windows.Controls.ComboBox { SelectedItem: string entry } combo)
        {
            viewModel.XPath.UseHistoryCommand.Execute(entry);
            combo.SelectedItem = null;
        }
    }

    private void OnTransformDiagnosticDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && TransformList.SelectedItem is Services.TransformDiagnostic diagnostic)
        {
            viewModel.GoToTransformDiagnosticCommand.Execute(diagnostic);
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && !viewModel.TryCloseAll())
        {
            e.Cancel = true;
        }
    }
}
