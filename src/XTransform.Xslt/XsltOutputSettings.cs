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

    /// <summary>True when the declaration has no <c>method</c>: a result whose root element is <c>html</c> in no namespace is then serialized as HTML (XSLT 2.0 §20.1).</summary>
    internal bool MethodDefaulted { get; init; }

    /// <summary>Returns these settings with another method, which is no longer a default.</summary>
    internal XsltOutputSettings WithMethod(string method) => new XsltOutputSettings
    {
        Method = method,
        Encoding = Encoding,
        Version = Version,
        Indent = Indent,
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
    internal XmlEmitterOptions ToXmlOptions() => new XmlEmitterOptions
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
        ByteOrderMark = ByteOrderMark,
    };

    /// <summary>Maps to <see cref="TextEmitterOptions"/> for <c>method="text"</c>.</summary>
    internal TextEmitterOptions ToTextOptions() => new TextEmitterOptions
    {
        Encoding = ResolveEncoding(),
        ByteOrderMark = ByteOrderMark,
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
        };
    }

    /// <summary>Maps to <see cref="HtmlFilterOptions"/> for <c>method="html"</c> or <c>method="xhtml"</c>; raises <c>SESU0011</c> for an unsupported normalization form.</summary>
    internal HtmlFilterOptions ToHtmlFilterOptions(bool xhtml)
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

        return new HtmlFilterOptions
        {
            Xhtml = xhtml,
            Html5 = IsHtml5(),
            IncludeContentType = IncludeContentType ?? true,
            MediaType = string.IsNullOrWhiteSpace(MediaType) ? "text/html" : MediaType!.Trim(),
            CharsetName = ResolveEncoding().WebName.ToUpperInvariant(),
            EscapeUriAttributes = EscapeUriAttributes ?? true,
            Normalization = form,
        };
    }
}
