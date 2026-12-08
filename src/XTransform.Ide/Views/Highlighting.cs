using System;
using System.IO;
using System.Reflection;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>Chooses the syntax highlighting for a document or an output.</summary>
internal static class Highlighting
{
    private static readonly Lazy<IHighlightingDefinition> s_xslt = new Lazy<IHighlightingDefinition>(LoadXslt);

    /// <summary>The XSLT definition: XML plus xsl: elements and XPath attribute values.</summary>
    public static IHighlightingDefinition Xslt => s_xslt.Value;

    /// <summary>The highlighting for a document of the given kind.</summary>
    /// <param name="kind">The document kind.</param>
    /// <returns>The definition.</returns>
    public static IHighlightingDefinition? For(DocumentKind kind) =>
        kind == DocumentKind.Xslt ? Xslt : HighlightingManager.Instance.GetDefinition("XML");

    /// <summary>The highlighting for a built-in name such as <c>XML</c> or <c>HTML</c>.</summary>
    /// <param name="name">The name, or <see langword="null"/> for no highlighting.</param>
    /// <returns>The definition, or <see langword="null"/>.</returns>
    public static IHighlightingDefinition? ByName(string? name) =>
        name is null ? null : HighlightingManager.Instance.GetDefinition(name);

    private static IHighlightingDefinition LoadXslt()
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("XTransform.Ide.Resources.Xslt.xshd")
            ?? throw new InvalidOperationException("The XSLT highlighting resource is missing.");
        using XmlReader reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
