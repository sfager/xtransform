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
            old.Debug.PauseReached -= OnPauseReached;
            old.Transform.ProfileShown -= OnProfileShown;
            old.ExitRequested -= OnExitRequested;
        }

        if (e.NewValue is MainViewModel current)
        {
            current.Debug.PauseReached += OnPauseReached;
            current.Transform.ProfileShown += OnProfileShown;
            current.ExitRequested += OnExitRequested;
        }
    }

    // A pause shows the Debug tab, where the call stack and variables are.
    private void OnPauseReached(object? sender, EventArgs e) => ToolTabs.SelectedItem = DebugTab;

    // A run started with Ctrl+F5 shows its profile.
    private void OnProfileShown(object? sender, EventArgs e) => ToolTabs.SelectedItem = ProfileTab;

    private void OnCallStackDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && CallStackList.SelectedItem is Services.DebugFrame frame)
        {
            viewModel.GoToDebugFrameCommand.Execute(frame);
        }
    }

    private void OnBreakpointDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && BreakpointGrid.SelectedItem is BreakpointRowViewModel row && e.OriginalSource is not System.Windows.Controls.TextBox)
        {
            viewModel.Debug.GoTo(row);
        }
    }

    // Delete removes the breakpoint, but not while its condition is being typed.
    private void OnBreakpointKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Delete && e.OriginalSource is not System.Windows.Controls.TextBox && BreakpointGrid.SelectedItem is BreakpointRowViewModel row)
        {
            row.Document.ToggleBreakpoint(row.Line);
            e.Handled = true;
        }
    }

    private void OnWatchKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Delete && DataContext is MainViewModel viewModel && WatchList.SelectedItem is WatchViewModel watch)
        {
            viewModel.Debug.RemoveWatchCommand.Execute(watch);
            e.Handled = true;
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

    private void OnProfileDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && ProfileList.SelectedItem is ProfileRowViewModel row)
        {
            viewModel.GoToProfileEntryCommand.Execute(row);
        }
    }

    // Clicking a column header sorts the profile by it.
    private void OnProfileHeaderClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is System.Windows.Controls.GridViewColumnHeader { Content: string header }
            && DataContext is MainViewModel viewModel)
        {
            ProfileSort? sort = header switch
            {
                "Template or function" => ProfileSort.Name,
                "Calls" => ProfileSort.Calls,
                "Total ms" => ProfileSort.Total,
                "Self ms" or "Self %" => ProfileSort.Self,
                _ => null,
            };
            if (sort is { } chosen)
            {
                viewModel.Transform.Profiling.SortByColumnCommand.Execute(chosen);
            }
        }
    }

    // Dropping files on the window opens them.
    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            viewModel.OpenFiles(paths);
            e.Handled = true;
        }
    }

    // Coming back to the IDE is when a file changed elsewhere is noticed.
    private void OnActivated(object? sender, EventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.CheckExternalChanges();
        }
    }

    /// <summary>Puts the window where it was, unless that place is no longer on any screen.</summary>
    /// <param name="saved">The remembered place, or <see langword="null"/>.</param>
    public void ApplyPlacement(Services.WindowSettings? saved)
    {
        if (saved is null || saved.Width < 200 || saved.Height < 150)
        {
            return;
        }

        // A monitor may have been unplugged since: require the title bar to be on the virtual screen, else keep the default place.
        Rect screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (screen.Contains(new Point(saved.Left + (saved.Width / 2), saved.Top + 10)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = saved.Left;
            Top = saved.Top;
            Width = saved.Width;
            Height = saved.Height;
        }

        if (saved.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>Where the window is now (its restored bounds when maximized or minimized).</summary>
    /// <returns>The place to remember.</returns>
    public Services.WindowSettings CapturePlacement()
    {
        Rect bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        return new Services.WindowSettings
        {
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height,
            Maximized = WindowState == WindowState.Maximized,
        };
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && !viewModel.TryCloseAll())
        {
            e.Cancel = true;
        }
    }
}
