using CommunityToolkit.Mvvm.ComponentModel;

namespace XTransform.Ide.ViewModels;

/// <summary>An editable row of the namespace bindings table. An empty prefix is the default element namespace.</summary>
internal sealed partial class NamespaceRowViewModel : ObservableObject
{
    [ObservableProperty]
    private string _prefix;

    [ObservableProperty]
    private string _uri;

    /// <summary>Creates a row.</summary>
    /// <param name="prefix">The prefix, or empty for the default element namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    public NamespaceRowViewModel(string prefix, string uri)
    {
        _prefix = prefix;
        _uri = uri;
    }
}
