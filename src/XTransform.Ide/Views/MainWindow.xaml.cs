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

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && !viewModel.TryCloseAll())
        {
            e.Cancel = true;
        }
    }
}
