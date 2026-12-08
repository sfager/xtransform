namespace XTransform;

/// <summary>The kind of an item in an <see cref="XPathResult"/>.</summary>
public enum XPathItemKind
{
    /// <summary>A document node.</summary>
    Document,

    /// <summary>An element node.</summary>
    Element,

    /// <summary>An attribute node.</summary>
    Attribute,

    /// <summary>A text node.</summary>
    Text,

    /// <summary>A comment node.</summary>
    Comment,

    /// <summary>A processing-instruction node.</summary>
    ProcessingInstruction,

    /// <summary>A namespace node.</summary>
    Namespace,

    /// <summary>An atomic value.</summary>
    Atomic,
}
