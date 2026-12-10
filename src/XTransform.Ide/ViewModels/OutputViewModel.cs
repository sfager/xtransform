using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace XTransform.Ide.ViewModels;

/// <summary>How a result is shown.</summary>
internal enum OutputViewMode
{
    /// <summary>As highlighted text.</summary>
    Source,

    /// <summary>Rendered as a web page (HTML and XHTML results only).</summary>
    Preview,
}

/// <summary>One result of a transformation, shown on its own tab: the principal result or a secondary result document.</summary>
internal sealed partial class OutputViewModel : ObservableObject
{
    [ObservableProperty]
    private OutputViewMode _viewMode;

    /// <summary>Creates an output.</summary>
    /// <param name="title">The tab title.</param>
    /// <param name="text">The text.</param>
    /// <param name="method">The output method: xml, html, xhtml or text.</param>
    /// <param name="viewMode">How to show it first; honoured only for a result that can be previewed.</param>
    public OutputViewModel(string title, string text, string method, OutputViewMode viewMode = OutputViewMode.Source)
    {
        Title = title;
        Text = text;
        Method = method;
        _viewMode = CanPreview ? viewMode : OutputViewMode.Source;
    }

    /// <summary>Raised when the user picks Source or Preview, but not when the view falls back to Source because it cannot preview.</summary>
    public event EventHandler<OutputViewMode>? ViewModeChosen;

    /// <summary>Shows the result the way the user picked.</summary>
    /// <param name="mode">Source or preview.</param>
    public void ChooseViewMode(OutputViewMode mode)
    {
        ViewMode = mode;
        ViewModeChosen?.Invoke(this, mode);
    }

    /// <summary>The tab title.</summary>
    public string Title { get; }

    /// <summary>The serialized result.</summary>
    public string Text { get; }

    /// <summary>The output method: xml, html, xhtml or text.</summary>
    public string Method { get; }

    /// <summary>True when the result can be rendered as a web page (the html and xhtml output methods).</summary>
    public bool CanPreview => Method is "html" or "xhtml";

    /// <summary>The name of the editor highlighting that suits the method, or <see langword="null"/> for none.</summary>
    public string? HighlightingName => Method switch
    {
        "html" => "HTML",
        "text" => null,
        _ => "XML",
    };

    /// <summary>The file extension to suggest when saving.</summary>
    public string Extension => Method switch
    {
        "html" or "xhtml" => ".html",
        "text" => ".txt",
        _ => ".xml",
    };
}
