// XSLT 2.0 §19.1 — xsl:result-document
//   Writes its content as a secondary result tree to the URI href resolves to (against the base output URI), serialized with the
//   named xsl:output definition (format) adjusted by the serialization attributes. Without an href the content is the principal
//   result tree. Two result trees for one URI are XTDE1490; the instruction in temporary output state is XTDE1480.

using System;
using System.Collections.Generic;
using System.IO;
using XTransform.Serialization;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>Compiled <c>xsl:result-document</c>.</summary>
internal sealed class ResultDocumentInstruction : XsltInstruction
{
    private readonly NamespaceBindings _namespaces;

    /// <summary>Initializes an xsl:result-document instruction.</summary>
    public ResultDocumentInstruction(
        CompiledAvt? href,
        CompiledAvt? format,
        IReadOnlyDictionary<string, CompiledAvt> serialization,
        XsltInstruction body,
        NamespaceBindings namespaces,
        SourceSpan location)
        : base(location)
    {
        Href = href;
        Format = format;
        Serialization = serialization;
        Body = body;
        _namespaces = namespaces;
    }

    /// <summary>The href attribute, or null for the principal result.</summary>
    public CompiledAvt? Href { get; }

    /// <summary>The format attribute: the lexical name of an xsl:output definition, or null for the unnamed one.</summary>
    public CompiledAvt? Format { get; }

    /// <summary>The serialization attributes (method, indent, ...) that override the named definition, by attribute name.</summary>
    public IReadOnlyDictionary<string, CompiledAvt> Serialization { get; }

    /// <summary>The content of the result tree.</summary>
    public XsltInstruction Body { get; }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        if (run.TemporaryOutputDepth > 0)
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE1480,
                "xsl:result-document cannot be evaluated while a temporary tree or a string is being built",
                Location);
        }

        string href = Href is null ? string.Empty : Href.Stringify(context, run).Trim();
        XsltOutputSettings settings = ResolveSettings(context, run);

        // An empty href is the principal result tree (§19.1): the content joins the tree being written to the principal destination.
        if (href.Length == 0)
        {
            Claim(run, string.Empty, "the principal result");
            if (run.PrincipalReceiver is { } principal)
            {
                // The principal result takes the serialization parameters given here, if nothing has been written to it yet; an explicit
                // xsl:result-document also lifts the version 1.0 exception to the xhtml default method (§20.1).
                run.Hooks.ChangePrincipalSettings?.Invoke(settings);

                // Content already written outside this instruction is a second tree for the same URI.
                if (principal.ContentCount != run.PrincipalContentAfterResultDocument)
                {
                    throw new XsltDynamicException(
                        XsltErrors.XTDE1490,
                        "The principal result tree is written both by xsl:result-document and by content outside it",
                        Location);
                }

                Body.Execute(context, principal, run);
                run.PrincipalContentAfterResultDocument = principal.ContentCount;
                return;
            }
        }

        Uri uri = Resolve(href, run);
        if (href.Length != 0)
        {
            Claim(run, uri.AbsoluteUri, uri.AbsoluteUri);
        }

        Write(context, run, uri, settings);
    }

    private void Claim(XsltRunState run, string key, string what)
    {
        if (!run.ResultDocumentUris.Add(key))
        {
            throw new XsltDynamicException(XsltErrors.XTDE1490, $"Two result trees are written to {what}", Location);
        }
    }

    private Uri Resolve(string href, XsltRunState run)
    {
        Uri? baseUri = run.Hooks.BaseOutputUri;
        try
        {
            if (Uri.TryCreate(href, UriKind.Absolute, out Uri? absolute))
            {
                return absolute;
            }

            if (baseUri is null)
            {
                // Implementation-defined (§19.1): without a base output URI a relative href resolves against the current directory.
                baseUri = new Uri(Path.GetFullPath(".") + Path.DirectorySeparatorChar);
            }

            return href.Length == 0 ? baseUri : new Uri(baseUri, href);
        }
        catch (UriFormatException ex)
        {
            throw new XsltDynamicException(XsltErrors.XTDE1490, $"The href '{href}' is not a usable URI: {ex.Message}", Location);
        }
    }

    private void Write(DynamicContext context, XsltRunState run, Uri uri, XsltOutputSettings settings)
    {
        XsltRunHooks hooks = run.Hooks;
        Stream stream;
        if (hooks.OpenResultDocument is null)
        {
            run.Warnings.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                XsltErrors.XTDE1490,
                $"The result document '{uri.AbsoluteUri}' was discarded because the transformer has no ResultDocumentHandler",
                Location));
            stream = Stream.Null;
        }
        else
        {
            stream = hooks.OpenResultDocument(uri);
        }

        IResultReceiver sink = OutputEmitterFactory.Create(settings, stream, run.NamePool);
        try
        {
            SequenceNormalizer normalizer = new SequenceNormalizer(sink, run.NamePool);
            normalizer.StartDocument();
            bool previous = run.RawOutputInResultDocument;
            run.RawOutputInResultDocument = true;
            try
            {
                Body.Execute(context, normalizer, run);
            }
            finally
            {
                run.RawOutputInResultDocument = previous;
            }

            normalizer.EndDocument();
        }
        finally
        {
            (sink as IDisposable)?.Dispose();
        }

        if (hooks.OpenResultDocument is not null)
        {
            hooks.CloseResultDocument?.Invoke(uri, stream);
        }
    }

    private XsltOutputSettings ResolveSettings(DynamicContext context, XsltRunState run)
    {
        XsltOutputSettings settings = run.Stylesheet.PrincipalOutput;
        if (Format is not null)
        {
            string raw = Format.Stringify(context, run).Trim();
            if (!LexicalQNameParser.TryResolve(raw, _namespaces, out QName name, out string? why)
                || !run.Stylesheet.Outputs.TryGetValue(name, out XsltOutputSettings? named))
            {
                throw new XsltDynamicException(
                    XsltErrors.XTDE1460,
                    $"The format '{raw}' of xsl:result-document names no xsl:output declaration" + (why is null ? string.Empty : ": " + why),
                    Location);
            }

            settings = named;
        }

        if (Serialization.Count == 0)
        {
            return settings;
        }

        string method = settings.Method;
        string encoding = settings.Encoding;
        string version = settings.Version;
        bool indent = settings.Indent;
        bool omit = settings.OmitXmlDeclaration;
        bool? standalone = settings.Standalone;
        string? doctypePublic = settings.DoctypePublic;
        string? doctypeSystem = settings.DoctypeSystem;
        bool? byteOrderMark = settings.ByteOrderMark;
        IReadOnlyList<QName> cdata = settings.CdataSectionElements;
        string? htmlVersion = settings.HtmlVersion;
        string? rawVersion = settings.RawVersion;
        bool? includeContentType = settings.IncludeContentType;
        bool? escapeUriAttributes = settings.EscapeUriAttributes;
        string? mediaType = settings.MediaType;
        string? normalizationForm = settings.NormalizationForm;
        bool? undeclarePrefixes = settings.UndeclarePrefixes;
        IReadOnlyDictionary<int, string>? characterMap = settings.CharacterMap;
        foreach (KeyValuePair<string, CompiledAvt> attribute in Serialization)
        {
            string value = attribute.Value.Stringify(context, run).Trim();
            switch (attribute.Key)
            {
                case "method":
                    method = value;
                    break;
                case "encoding":
                    encoding = value;
                    break;
                case "version":
                    version = value == "1.1" ? "1.1" : "1.0";
                    rawVersion = value;
                    break;
                case "undeclare-prefixes":
                    undeclarePrefixes = YesNo(attribute.Key, value);
                    break;
                case "html-version":
                    htmlVersion = value;
                    break;
                case "include-content-type":
                    includeContentType = YesNo(attribute.Key, value);
                    break;
                case "escape-uri-attributes":
                    escapeUriAttributes = YesNo(attribute.Key, value);
                    break;
                case "media-type":
                    mediaType = value;
                    break;
                case "use-character-maps":
                    // The maps named here are added to those of the output definition, and take priority over them.
                    Dictionary<int, string> merged = characterMap is null ? new Dictionary<int, string>() : new Dictionary<int, string>(characterMap.Count);
                    if (characterMap is not null)
                    {
                        foreach (KeyValuePair<int, string> entry in characterMap)
                        {
                            merged[entry.Key] = entry.Value;
                        }
                    }

                    CharacterMapCollector.Merge(value, _namespaces, run.Stylesheet.CharacterMaps, merged);
                    characterMap = merged;
                    break;
                case "normalization-form":
                    normalizationForm = value;
                    break;
                case "indent":
                    indent = YesNo(attribute.Key, value);
                    break;
                case "omit-xml-declaration":
                    omit = YesNo(attribute.Key, value);
                    break;
                case "standalone":
                    standalone = value == "omit" ? null : YesNo(attribute.Key, value);
                    break;
                case "doctype-public":
                    doctypePublic = value;
                    break;
                case "doctype-system":
                    doctypeSystem = value;
                    break;
                case "byte-order-mark":
                    byteOrderMark = YesNo(attribute.Key, value);
                    break;
                case "cdata-section-elements":
                    // The names given here are added to those of the output definition.
                    List<QName> names = new List<QName>(cdata);
                    foreach (string token in value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!LexicalQNameParser.TryResolveElementName(token, _namespaces, out QName name, out string? why))
                        {
                            throw new XsltDynamicException(
                                XsltErrors.XTDE0030,
                                $"Invalid cdata-section-elements entry '{token}' on xsl:result-document: {why}",
                                Location);
                        }

                        names.Add(name);
                    }

                    cdata = names;
                    break;
            }
        }

        return new XsltOutputSettings
        {
            Method = method,
            Encoding = encoding,
            Version = version,
            Indent = indent,
            OmitXmlDeclaration = omit,
            Standalone = standalone,
            DoctypePublic = doctypePublic,
            DoctypeSystem = doctypeSystem,
            CdataSectionElements = cdata,
            ByteOrderMark = byteOrderMark,
            MethodDefaulted = settings.MethodDefaulted && !Serialization.ContainsKey("method"),
            HtmlVersion = htmlVersion,
            RawVersion = rawVersion,
            IncludeContentType = includeContentType,
            EscapeUriAttributes = escapeUriAttributes,
            MediaType = mediaType,
            NormalizationForm = normalizationForm,
            CharacterMap = characterMap,
            UndeclarePrefixes = undeclarePrefixes,
        };
    }

    private bool YesNo(string attribute, string value) => value switch
    {
        "yes" or "true" or "1" => true,
        "no" or "false" or "0" => false,
        _ => throw new XsltDynamicException(
            XsltErrors.XTDE0030,
            $"The {attribute} attribute of xsl:result-document must be yes or no, got '{value}'",
            Location),
    };
}
