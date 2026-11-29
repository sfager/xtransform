// The effective serialization parameters of one (named or unnamed) xsl:output definition,
// after merging every declaration of that name (XSLT 2.0 §20). Exposed publicly through
// XsltExecutable.OutputSettings.

using System;
using System.Collections.Generic;
using XTransform.Serialization;
using XTransform.Xdm;

namespace XTransform;

/// <summary>
/// Serialization parameters (design.md, Stage 4): one property per <c>xsl:output</c>
/// attribute the engine honours, after merging every declaration of the same name.
/// </summary>
public sealed class XsltOutputSettings
{
    /// <summary>Serialization method: <c>xml</c> (default), <c>html</c>, <c>xhtml</c>, <c>text</c> or a prefixed QName.</summary>
    public string Method { get; init; } = "xml";

    /// <summary>Encoding name. Default <c>utf-8</c>.</summary>
    public string Encoding { get; init; } = "utf-8";

    /// <summary><c>version</c>: <c>1.1</c> escapes the control characters XML 1.0 forbids as character references; any other value is <c>1.0</c>.</summary>
    public string Version { get; init; } = "1.0";

    /// <summary><c>indent</c>.</summary>
    public bool Indent { get; init; }

    /// <summary><c>omit-xml-declaration</c>.</summary>
    public bool OmitXmlDeclaration { get; init; }

    /// <summary><c>standalone</c>; <see langword="null"/> for <c>omit</c> or absent.</summary>
    public bool? Standalone { get; init; }

    /// <summary><c>doctype-public</c>.</summary>
    public string? DoctypePublic { get; init; }

    /// <summary><c>doctype-system</c>.</summary>
    public string? DoctypeSystem { get; init; }

    /// <summary><c>cdata-section-elements</c>, accumulated across all declarations.</summary>
    public IReadOnlyList<QName> CdataSectionElements { get; init; } = Array.Empty<QName>();

    /// <summary><c>byte-order-mark</c>; <see langword="null"/> means the encoding's default.</summary>
    public bool? ByteOrderMark { get; init; }

    /// <summary><c>html-version</c> as written, or <see langword="null"/> when absent; 5 selects HTML 5 for the html and xhtml methods.</summary>
    internal string? HtmlVersion { get; init; }

    /// <summary><c>version</c> as written, or <see langword="null"/> when absent; for the html method it is the HTML version.</summary>
    internal string? RawVersion { get; init; }

    /// <summary><c>include-content-type</c>: whether the html and xhtml methods add a <c>meta</c> element to <c>head</c>; absent means yes.</summary>
    internal bool? IncludeContentType { get; init; }

    /// <summary><c>escape-uri-attributes</c>: absent means yes.</summary>
    internal bool? EscapeUriAttributes { get; init; }

    /// <summary><c>media-type</c> as written, or <see langword="null"/> (then <c>text/html</c> for the html and xhtml methods).</summary>
    internal string? MediaType { get; init; }

    /// <summary><c>normalization-form</c> as written, or <see langword="null"/> when absent.</summary>
    internal string? NormalizationForm { get; init; }

    /// <summary>The character map of the declaration: the characters to replace by strings (XSLT 2.0 §20.1), after <c>use-character-maps</c> is resolved; <see langword="null"/> for none.</summary>
    internal IReadOnlyDictionary<int, string>? CharacterMap { get; init; }

    /// <summary><c>undeclare-prefixes</c>; absent means no.</summary>
    internal bool? UndeclarePrefixes { get; init; }

    /// <summary>True when the declaration has no <c>method</c>: a result whose root element is <c>html</c> in no namespace is then serialized as HTML (XSLT 2.0 §20.1).</summary>
    internal bool MethodDefaulted { get; init; }

    /// <summary>Returns these settings with another method, which is no longer a default.</summary>
    internal XsltOutputSettings WithMethod(string method, bool? indent = null) => new XsltOutputSettings
    {
        Method = method,
        Encoding = Encoding,
        Version = Version,
        Indent = indent ?? Indent,
        OmitXmlDeclaration = OmitXmlDeclaration,
        Standalone = Standalone,
        DoctypePublic = DoctypePublic,
        DoctypeSystem = DoctypeSystem,
        CdataSectionElements = CdataSectionElements,
        ByteOrderMark = ByteOrderMark,
        HtmlVersion = HtmlVersion,
        RawVersion = RawVersion,
        IncludeContentType = IncludeContentType,
        EscapeUriAttributes = EscapeUriAttributes,
        MediaType = MediaType,
        NormalizationForm = NormalizationForm,
        CharacterMap = CharacterMap,
        UndeclarePrefixes = UndeclarePrefixes,
    };

    /// <summary>The settings used when a stylesheet has no <c>xsl:output</c>.</summary>
    internal static XsltOutputSettings Default { get; } = new XsltOutputSettings { MethodDefaulted = true };

    /// <summary>Resolves <see cref="Encoding"/>; raises <c>SESU0007</c> for an unknown name.</summary>
    internal System.Text.Encoding ResolveEncoding()
    {
        try
        {
            return System.Text.Encoding.GetEncoding(Encoding);
        }
        catch (ArgumentException)
        {
            throw new XsltDynamicException(
                XsltErrors.SESU0007,
                $"Output encoding '{Encoding}' is not supported",
                SourceSpan.None);
        }
    }

    /// <summary>Maps to <see cref="XmlEmitterOptions"/> for <c>method="xml"</c>.</summary>
    internal XmlEmitterOptions ToXmlOptions()
    {
        CheckPublicIdentifier();

        // Serialization 2.0 §5.1 and 3.0 §5.1: parameters that cannot be combined.
        if (OmitXmlDeclaration && (Standalone is not null || (Version != "1.0" && DoctypeSystem is not null)))
        {
            throw new XsltDynamicException(
                XsltErrors.SEPM0009,
                "omit-xml-declaration is yes, and standalone is specified or the version is not 1.0 with a doctype-system",
                SourceSpan.None);
        }

        if (UndeclarePrefixes == true && Version == "1.0")
        {
            throw new XsltDynamicException(XsltErrors.SEPM0010, "undeclare-prefixes is yes but the version is 1.0", SourceSpan.None);
        }

        return CreateXmlOptions();
    }

    // doctype-public is a public identifier: only the characters #x20, #xD, #xA, letters, digits and -'()+,./:=?;!*#@$_% (Serialization 2.0 §3).
    private void CheckPublicIdentifier()
    {
        if (DoctypePublic is null)
        {
            return;
        }

        foreach (char c in DoctypePublic)
        {
            bool valid = c is ' ' or '\r' or '\n' || (c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9')
                || c is '-' or '\'' or '(' or ')' or '+' or ',' or '.' or '/' or ':' or '=' or '?' or ';' or '!' or '*' or '#' or '@' or '$' or '_' or '%';
            if (!valid)
            {
                throw new XsltDynamicException(
                    XsltErrors.SEPM0016,
                    $"The doctype-public value '{DoctypePublic}' is not a public identifier",
                    SourceSpan.None);
            }
        }
    }

    private XmlEmitterOptions CreateXmlOptions() => new XmlEmitterOptions
    {
        Encoding = ResolveEncoding(),
        Indent = Indent,
        Version = Version,
        OmitXmlDeclaration = OmitXmlDeclaration,
        Standalone = Standalone,
        DoctypePublic = DoctypePublic,
        DoctypeSystem = DoctypeSystem,
        CdataSectionElements = CdataSectionElements,
        Xhtml = Method == "xhtml",
        Html5 = IsHtml5(),
        RawSpans = true,
        ByteOrderMark = ByteOrderMark,
    };

    /// <summary>Maps to <see cref="TextEmitterOptions"/> for <c>method="text"</c>.</summary>
    internal TextEmitterOptions ToTextOptions() => new TextEmitterOptions
    {
        Encoding = ResolveEncoding(),
        ByteOrderMark = ByteOrderMark,
        RawSpans = true,
    };

    /// <summary>True when <see cref="HtmlVersion"/> (or, for the html method, <see cref="RawVersion"/>) asks for HTML 5.</summary>
    internal bool IsHtml5()
    {
        string? raw = HtmlVersion ?? (Method == "html" ? RawVersion : null);
        return raw is not null && (raw.Trim() == "5" || raw.Trim() == "5.0");
    }

    /// <summary>
    /// Maps to <see cref="HtmlEmitterOptions"/> for <c>method="html"</c>; raises <c>SESU0013</c> for an HTML version that is not supported
    /// and <c>SESU0007</c> for an unknown encoding.
    /// </summary>
    internal HtmlEmitterOptions ToHtmlOptions()
    {
        CheckPublicIdentifier();

        // The version of the html method is the HTML version: 4.0, 4.01 or 5.0 (a stylesheet written for XSLT 1.0 may say 1.0).
        string? raw = (HtmlVersion ?? RawVersion)?.Trim();
        if (raw is not null && raw is not ("1.0" or "4.0" or "4.01" or "5" or "5.0"))
        {
            throw new XsltDynamicException(
                XsltErrors.SESU0013,
                $"The version '{raw}' of the html output method is not supported (4.0, 4.01 and 5.0 are)",
                SourceSpan.None);
        }

        return new HtmlEmitterOptions
        {
            Encoding = ResolveEncoding(),
            ByteOrderMark = ByteOrderMark,
            Indent = Indent,
            DoctypePublic = DoctypePublic,
            DoctypeSystem = DoctypeSystem,
            Html5 = IsHtml5(),
            RawSpans = true,
        };
    }

    /// <summary>The Unicode normalization form to apply, or <see langword="null"/> for none; raises <c>SESU0011</c> for a form that is not supported.</summary>
    internal System.Text.NormalizationForm? ParseNormalizationForm()
    {
        System.Text.NormalizationForm? form = null;
        string? raw = NormalizationForm?.Trim();
        switch (raw)
        {
            case null:
            case "none":
                break;
            case "NFC":
                form = System.Text.NormalizationForm.FormC;
                break;
            case "NFD":
                form = System.Text.NormalizationForm.FormD;
                break;
            case "NFKC":
                form = System.Text.NormalizationForm.FormKC;
                break;
            case "NFKD":
                form = System.Text.NormalizationForm.FormKD;
                break;
            default:
                // "fully-normalized" is implementation-defined (Serialization 2.0 §4); this engine does not support it.
                throw new XsltDynamicException(
                    XsltErrors.SESU0011,
                    $"The normalization form '{raw}' is not supported (NFC, NFD, NFKC, NFKD and none are)",
                    SourceSpan.None);
        }

        return form;
    }

    /// <summary>Maps to <see cref="HtmlFilterOptions"/> for <c>method="html"</c> or <c>method="xhtml"</c>; raises <c>SESU0011</c> for an unsupported normalization form.</summary>
    internal HtmlFilterOptions ToHtmlFilterOptions(bool xhtml)
    {
        return new HtmlFilterOptions
        {
            Xhtml = xhtml,
            Html5 = IsHtml5(),
            IncludeContentType = IncludeContentType ?? true,
            MediaType = string.IsNullOrWhiteSpace(MediaType) ? "text/html" : MediaType!.Trim(),
            CharsetName = ResolveEncoding().WebName.ToUpperInvariant(),
            EscapeUriAttributes = EscapeUriAttributes ?? true,
        };
    }
}
