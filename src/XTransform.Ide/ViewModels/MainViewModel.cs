using CommunityToolkit.Mvvm.ComponentModel;

namespace XTransform.Ide.ViewModels;

/// <summary>The view model of the main window.</summary>
internal sealed partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private string _title = "XTransform IDE";

    [ObservableProperty]
    private string _status = "Ready";
}
