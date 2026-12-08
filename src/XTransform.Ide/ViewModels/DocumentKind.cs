namespace XTransform.Ide.ViewModels;

/// <summary>The kinds of document the IDE edits.</summary>
internal enum DocumentKind
{
    /// <summary>An XML document, usable as the source of a transformation or an XPath query.</summary>
    Xml,

    /// <summary>An XSLT stylesheet.</summary>
    Xslt,
}
