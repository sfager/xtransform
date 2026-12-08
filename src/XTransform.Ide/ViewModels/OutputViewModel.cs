namespace XTransform.Ide.ViewModels;

/// <summary>One result of a transformation, shown on its own tab: the principal result or a secondary result document.</summary>
internal sealed class OutputViewModel
{
    /// <summary>Creates an output.</summary>
    /// <param name="title">The tab title.</param>
    /// <param name="text">The text.</param>
    /// <param name="method">The output method: xml, html, xhtml or text.</param>
    public OutputViewModel(string title, string text, string method)
    {
        Title = title;
        Text = text;
        Method = method;
    }

    /// <summary>The tab title.</summary>
    public string Title { get; }

    /// <summary>The serialized result.</summary>
    public string Text { get; }

    /// <summary>The output method: xml, html, xhtml or text.</summary>
    public string Method { get; }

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
