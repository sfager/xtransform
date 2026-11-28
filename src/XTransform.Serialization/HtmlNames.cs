// XSLT 2.0 and XQuery 1.0 Serialization §6 (xhtml) and §7 (html): the element and attribute tables the two methods share.

using System;
using System.Collections.Generic;

namespace XTransform.Serialization;

/// <summary>The HTML element and attribute name tables of the html and xhtml output methods.</summary>
internal static class HtmlNames
{
    /// <summary>The XHTML namespace.</summary>
    public const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    // Elements with an empty content model: the html method writes a start tag only, xhtml writes "<br />" when there are no children
    // (Serialization 2.0 §6 and §7.1). The HTML 5 additions apply when html-version is 5.
    private static readonly HashSet<string> s_void = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "basefont", "br", "col", "frame", "hr", "img", "input", "isindex", "link", "meta", "param",
    };

    private static readonly HashSet<string> s_void5 = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "keygen", "link", "meta", "param", "source", "track", "wbr",
        "basefont", "frame", "isindex", "command",
    };

    // Attributes written in minimized form by the html method (Serialization 2.0 §7.1, boolean attributes).
    private static readonly HashSet<string> s_boolean = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "checked", "compact", "declare", "defer", "disabled", "ismap", "multiple", "nohref", "noresize", "noshade", "nowrap",
        "readonly", "selected",
    };

    // Elements whose content is not indented and whose text is not escaped.
    private static readonly HashSet<string> s_rawText = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style",
    };

    private static readonly HashSet<string> s_preformatted = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "pre", "script", "style", "textarea", "xmp", "listing", "plaintext",
    };

    // Inline elements: the html method adds no whitespace around them (Serialization 2.0 §7.1).
    private static readonly HashSet<string> s_inline = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "tt", "i", "b", "u", "s", "strike", "big", "small", "em", "strong", "dfn", "code", "samp", "kbd", "var", "cite", "abbr",
        "acronym", "a", "img", "applet", "object", "font", "basefont", "br", "script", "map", "q", "sub", "sup", "span", "bdo",
        "iframe", "input", "select", "textarea", "label", "button", "ins", "del",
    };

    // Attributes whose value is a URI (Serialization 2.0 §7.2, §6): "element/attribute".
    private static readonly HashSet<string> s_uriAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "a/href", "a/name", "applet/codebase", "area/href", "base/href", "blockquote/cite", "body/background", "button/formaction",
        "command/icon", "del/cite", "form/action", "frame/longdesc", "frame/src", "head/profile", "html/manifest", "iframe/longdesc",
        "iframe/src", "img/longdesc", "img/src", "img/usemap", "input/formaction", "input/src", "input/usemap", "ins/cite",
        "link/href", "object/archive", "object/classid", "object/codebase", "object/data", "object/usemap", "q/cite", "script/src",
        "source/src", "track/src", "video/poster", "video/src", "audio/src",
    };

    /// <summary>True when the element has an empty content model.</summary>
    public static bool IsVoid(string localName, bool html5) => (html5 ? s_void5 : s_void).Contains(localName);

    /// <summary>True when the attribute is written without a value when it equals its own name.</summary>
    public static bool IsBooleanAttribute(string localName) => s_boolean.Contains(localName);

    /// <summary>True when the element's text is written as it is (<c>script</c>, <c>style</c>).</summary>
    public static bool IsRawText(string localName) => s_rawText.Contains(localName);

    /// <summary>True when no whitespace may be added inside the element.</summary>
    public static bool IsPreformatted(string localName) => s_preformatted.Contains(localName);

    /// <summary>True for an inline element.</summary>
    public static bool IsInline(string localName) => s_inline.Contains(localName);

    /// <summary>True when the attribute holds a URI that <c>escape-uri-attributes</c> escapes.</summary>
    public static bool IsUriAttribute(string element, string attribute) => s_uriAttributes.Contains(element + "/" + attribute);
}
