using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;
using System.Xml.Xsl;
using XTransform.Xdm;

namespace XTransform.Compat;

/// <summary>
/// A drop-in for <c>System.Xml.Xsl.XslCompiledTransform</c> that runs the stylesheet with the XTransform engine. The members and
/// their parameters are those of the framework class; <see cref="XsltArgumentList"/> and <see cref="XsltSettings"/> are the
/// framework's own types. Instances are safe to share between threads once loaded.
/// </summary>
public sealed class XslCompiledTransform
{
    private const int MaxVariants = 8;

    private volatile LoadedStylesheet? _loaded;

    /// <summary>Initializes a new instance.</summary>
    public XslCompiledTransform()
    {
    }

    /// <summary>Initializes a new instance. <paramref name="enableDebug"/> is accepted and ignored: there is no generated code to debug.</summary>
    /// <param name="enableDebug">Ignored.</param>
    public XslCompiledTransform(bool enableDebug)
    {
    }

    /// <summary>The <c>xsl:output</c> of the loaded stylesheet as writer settings, or null before a stylesheet is loaded.</summary>
    public XmlWriterSettings? OutputSettings => _loaded?.OutputSettings;

    // ── Load ────────────────────────────────────────────────────────────────

    /// <summary>Loads the stylesheet at a URI.</summary>
    /// <param name="stylesheetUri">The URI of the stylesheet.</param>
    public void Load(string stylesheetUri) => Load(stylesheetUri, null, null);

    /// <summary>Loads the stylesheet at a URI with settings and a resolver for <c>xsl:include</c> and <c>xsl:import</c>.</summary>
    /// <param name="stylesheetUri">The URI of the stylesheet.</param>
    /// <param name="settings">Feature settings; null means <see cref="XsltSettings.Default"/>.</param>
    /// <param name="stylesheetResolver">Resolves included and imported modules; null allows local files only.</param>
    public void Load(string stylesheetUri, XsltSettings? settings, XmlResolver? stylesheetResolver)
    {
        Require(stylesheetUri, nameof(stylesheetUri));
        Uri baseUri = Uri.TryCreate(stylesheetUri, UriKind.Absolute, out Uri? absolute)
            ? absolute
            : new Uri(Path.GetFullPath(stylesheetUri));
        XmlReaderSettings readerSettings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = stylesheetResolver };
        using XmlReader reader = XmlReader.Create(baseUri.AbsoluteUri, readerSettings);
        LoadCore(reader, baseUri, settings, stylesheetResolver);
    }

    /// <summary>Loads the stylesheet an <see cref="XmlReader"/> reads.</summary>
    /// <param name="stylesheet">The reader; it is read to its end.</param>
    public void Load(XmlReader stylesheet) => Load(stylesheet, null, null);

    /// <summary>Loads the stylesheet an <see cref="XmlReader"/> reads, with settings and a resolver.</summary>
    /// <param name="stylesheet">The reader; it is read to its end.</param>
    /// <param name="settings">Feature settings; null means <see cref="XsltSettings.Default"/>.</param>
    /// <param name="stylesheetResolver">Resolves included and imported modules; null allows local files only.</param>
    public void Load(XmlReader stylesheet, XsltSettings? settings, XmlResolver? stylesheetResolver)
    {
        Require(stylesheet, nameof(stylesheet));
        Uri? baseUri = stylesheet.BaseURI.Length > 0 && Uri.TryCreate(stylesheet.BaseURI, UriKind.Absolute, out Uri? uri) ? uri : null;
        LoadCore(stylesheet, baseUri, settings, stylesheetResolver);
    }

    /// <summary>Loads the stylesheet a navigable document holds.</summary>
    /// <param name="stylesheet">The stylesheet document.</param>
    public void Load(IXPathNavigable stylesheet) => Load(stylesheet, null, null);

    /// <summary>Loads the stylesheet a navigable document holds, with settings and a resolver.</summary>
    /// <param name="stylesheet">The stylesheet document.</param>
    /// <param name="settings">Feature settings; null means <see cref="XsltSettings.Default"/>.</param>
    /// <param name="stylesheetResolver">Resolves included and imported modules; null allows local files only.</param>
    public void Load(IXPathNavigable stylesheet, XsltSettings? settings, XmlResolver? stylesheetResolver)
    {
        Require(stylesheet, nameof(stylesheet));
        XPathNavigator navigator = stylesheet.CreateNavigator()!;
        Uri? baseUri = navigator.BaseURI.Length > 0 && Uri.TryCreate(navigator.BaseURI, UriKind.Absolute, out Uri? uri) ? uri : null;
        using XmlReader reader = navigator.ReadSubtree();
        LoadCore(reader, baseUri, settings, stylesheetResolver);
    }

    private void LoadCore(XmlReader reader, Uri? baseUri, XsltSettings? settings, XmlResolver? stylesheetResolver)
    {
        XDocument document;
        try
        {
            document = XDocument.Load(reader, LoadOptions.SetBaseUri);
        }
        catch (XmlException ex)
        {
            throw new XsltException(ex.Message, ex);
        }

        // As in the framework, enabling script is harmless unless the stylesheet has a script block; script is not supported here.
        if (settings is not null && settings.EnableScript && document.Descendants(XName.Get("script", NodeSetFunction.MsxslNamespace)).Any())
        {
            throw new NotSupportedException("Embedded script (msxsl:script) is not supported");
        }

        LoadedStylesheet loaded = new LoadedStylesheet(document, baseUri, settings?.EnableDocumentFunction ?? false, stylesheetResolver);
        try
        {
            loaded.Initialize();
        }
        catch (XTransformException ex)
        {
            throw new XsltCompileException(ex, baseUri?.AbsoluteUri ?? string.Empty, ex.Location.Line, ex.Location.Column);
        }

        _loaded = loaded;
    }

    // ── Transform: input from a URI ─────────────────────────────────────────

    /// <summary>Transforms the document at a URI and writes the result to a file.</summary>
    /// <param name="inputUri">The URI of the source document.</param>
    /// <param name="resultsFile">The file to write.</param>
    public void Transform(string inputUri, string resultsFile)
    {
        Require(resultsFile, nameof(resultsFile));
        using FileStream stream = File.Create(resultsFile);
        Transform(inputUri, null, stream);
    }

    /// <summary>Transforms the document at a URI and writes the result to an <see cref="XmlWriter"/>.</summary>
    /// <param name="inputUri">The URI of the source document.</param>
    /// <param name="results">The writer.</param>
    public void Transform(string inputUri, XmlWriter results) => Transform(inputUri, null, results);

    /// <summary>Transforms the document at a URI with arguments and writes the result to an <see cref="XmlWriter"/>.</summary>
    /// <param name="inputUri">The URI of the source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    public void Transform(string inputUri, XsltArgumentList? arguments, XmlWriter results)
    {
        using XmlReader reader = OpenInput(inputUri);
        Transform(reader, arguments, results, null);
    }

    /// <summary>Transforms the document at a URI with arguments and writes the result to a stream.</summary>
    /// <param name="inputUri">The URI of the source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The stream.</param>
    public void Transform(string inputUri, XsltArgumentList? arguments, Stream results)
    {
        using XmlReader reader = OpenInput(inputUri);
        Transform(reader, arguments, results, null);
    }

    /// <summary>Transforms the document at a URI with arguments and writes the result to a <see cref="TextWriter"/>.</summary>
    /// <param name="inputUri">The URI of the source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    public void Transform(string inputUri, XsltArgumentList? arguments, TextWriter results)
    {
        using XmlReader reader = OpenInput(inputUri);
        Transform(reader, arguments, results, null);
    }

    // ── Transform: input from an XmlReader ──────────────────────────────────

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads and writes the result to an <see cref="XmlWriter"/>.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="results">The writer.</param>
    public void Transform(XmlReader input, XmlWriter results) => Transform(input, null, results, null);

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads with arguments and writes the result to an <see cref="XmlWriter"/>.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    public void Transform(XmlReader input, XsltArgumentList? arguments, XmlWriter results) => Transform(input, arguments, results, null);

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads with arguments and writes the result to a stream.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The stream.</param>
    public void Transform(XmlReader input, XsltArgumentList? arguments, Stream results) => Transform(input, arguments, results, null);

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads with arguments and writes the result to a <see cref="TextWriter"/>.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    public void Transform(XmlReader input, XsltArgumentList? arguments, TextWriter results) => Transform(input, arguments, results, null);

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads; <c>document()</c> uses the given resolver.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    /// <param name="documentResolver">Resolves <c>document()</c>; null resolves nothing.</param>
    public void Transform(XmlReader input, XsltArgumentList? arguments, XmlWriter results, XmlResolver? documentResolver)
    {
        Require(input, nameof(input));
        Require(results, nameof(results));
        Run(arguments, documentResolver, (transformer, _) => transformer.Transform(input, results));
    }

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads; <c>document()</c> uses the given resolver.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The stream.</param>
    /// <param name="documentResolver">Resolves <c>document()</c>; null resolves nothing.</param>
    private void Transform(XmlReader input, XsltArgumentList? arguments, Stream results, XmlResolver? documentResolver)
    {
        Require(input, nameof(input));
        Require(results, nameof(results));
        Run(arguments, documentResolver, (transformer, executable) =>
        {
            using StreamWriter writer = new StreamWriter(results, ResolveEncoding(executable.OutputSettings), 1024, leaveOpen: true);
            transformer.Transform(input, writer);
            writer.Flush();
        });
    }

    /// <summary>Transforms the document an <see cref="XmlReader"/> reads; <c>document()</c> uses the given resolver.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    /// <param name="documentResolver">Resolves <c>document()</c>; null resolves nothing.</param>
    private void Transform(XmlReader input, XsltArgumentList? arguments, TextWriter results, XmlResolver? documentResolver)
    {
        Require(input, nameof(input));
        Require(results, nameof(results));
        Run(arguments, documentResolver, (transformer, _) => transformer.Transform(input, results));
    }

    // ── Transform: input from a navigable document ──────────────────────────

    /// <summary>Transforms a navigable document and writes the result to an <see cref="XmlWriter"/>.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="results">The writer.</param>
    public void Transform(IXPathNavigable input, XmlWriter results) => Transform(input, null, results, null);

    /// <summary>Transforms a navigable document with arguments and writes the result to an <see cref="XmlWriter"/>.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    public void Transform(IXPathNavigable input, XsltArgumentList? arguments, XmlWriter results) => Transform(input, arguments, results, null);

    /// <summary>Transforms a navigable document with arguments and writes the result to a stream.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The stream.</param>
    public void Transform(IXPathNavigable input, XsltArgumentList? arguments, Stream results) => Transform(input, arguments, results, null);

    /// <summary>Transforms a navigable document with arguments and writes the result to a <see cref="TextWriter"/>.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    public void Transform(IXPathNavigable input, XsltArgumentList? arguments, TextWriter results) => Transform(input, arguments, results, null);

    /// <summary>Transforms a navigable document; <c>document()</c> uses the given resolver.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    /// <param name="documentResolver">Resolves <c>document()</c>; null resolves nothing.</param>
    public void Transform(IXPathNavigable input, XsltArgumentList? arguments, XmlWriter results, XmlResolver? documentResolver)
    {
        Require(input, nameof(input));
        using XmlReader reader = input.CreateNavigator()!.ReadSubtree();
        Transform(reader, arguments, results, documentResolver);
    }

    /// <summary>Transforms a navigable document; <c>document()</c> uses the given resolver.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The stream.</param>
    /// <param name="documentResolver">Resolves <c>document()</c>; null resolves nothing.</param>
    private void Transform(IXPathNavigable input, XsltArgumentList? arguments, Stream results, XmlResolver? documentResolver)
    {
        Require(input, nameof(input));
        using XmlReader reader = input.CreateNavigator()!.ReadSubtree();
        Transform(reader, arguments, results, documentResolver);
    }

    /// <summary>Transforms a navigable document; <c>document()</c> uses the given resolver.</summary>
    /// <param name="input">The source document.</param>
    /// <param name="arguments">Parameters and extension objects; may be null.</param>
    /// <param name="results">The writer.</param>
    /// <param name="documentResolver">Resolves <c>document()</c>; null resolves nothing.</param>
    private void Transform(IXPathNavigable input, XsltArgumentList? arguments, TextWriter results, XmlResolver? documentResolver)
    {
        Require(input, nameof(input));
        using XmlReader reader = input.CreateNavigator()!.ReadSubtree();
        Transform(reader, arguments, results, documentResolver);
    }

    // ── Core ────────────────────────────────────────────────────────────────

    private static XmlReader OpenInput(string inputUri)
    {
        Require(inputUri, nameof(inputUri));
        return XmlReader.Create(inputUri, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null });
    }

    private void Run(XsltArgumentList? arguments, XmlResolver? documentResolver, Action<XsltTransformer, XsltExecutable> run)
    {
        LoadedStylesheet loaded = _loaded ?? throw new InvalidOperationException("Call Load before Transform");
        try
        {
            XsltExecutable executable = loaded.GetExecutable(arguments, documentResolver);
            XsltTransformer transformer = executable.CreateTransformer();
            foreach (QName parameter in executable.GlobalParameters)
            {
                object? value = arguments?.GetParam(parameter.LocalName, parameter.NamespaceUri);
                if (value is not null)
                {
                    transformer.SetParameter(parameter, ClrValues.ToXdm(value));
                }
            }

            run(transformer, executable);
        }
        catch (XTransformException ex)
        {
            throw new XsltException(ex.Message, ex);
        }
    }

    internal static Encoding ResolveEncoding(XsltOutputSettings settings)
    {
        if (string.Equals(settings.Encoding, "utf-8", StringComparison.OrdinalIgnoreCase))
        {
            return new UTF8Encoding(settings.ByteOrderMark ?? true);
        }

        try
        {
            return Encoding.GetEncoding(settings.Encoding);
        }
        catch (ArgumentException)
        {
            return new UTF8Encoding(false);
        }
    }

    private static void Require(object? value, string name)
    {
        if (value is null)
        {
            throw new ArgumentNullException(name);
        }
    }

    // ── One loaded stylesheet and the executables compiled from it ──────────

    private sealed class LoadedStylesheet
    {
        private static readonly string[] s_nodeSetNamespaces = { NodeSetFunction.MsxslNamespace, NodeSetFunction.ExslNamespace };

        private readonly XDocument _document;
        private readonly Uri? _baseUri;
        private readonly bool _enableDocumentFunction;
        private readonly XmlResolver? _stylesheetResolver;
        private readonly string[] _namespaces;
        private readonly object _sync = new object();
        private readonly List<Variant> _variants = new List<Variant>();

        public LoadedStylesheet(XDocument document, Uri? baseUri, bool enableDocumentFunction, XmlResolver? stylesheetResolver)
        {
            _document = document;
            _baseUri = baseUri;
            _enableDocumentFunction = enableDocumentFunction;
            _stylesheetResolver = stylesheetResolver;
            _namespaces = document.Descendants()
                .Attributes()
                .Where(a => a.IsNamespaceDeclaration)
                .Select(a => a.Value)
                .Where(uri => uri.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        public XmlWriterSettings? OutputSettings { get; private set; }

        /// <summary>
        /// Compiles the stylesheet with no extension objects, to report its errors from <c>Load</c>. A stylesheet whose only errors
        /// are unknown functions may be waiting for an extension object, so those errors wait for <c>Transform</c>.
        /// </summary>
        public void Initialize()
        {
            try
            {
                Variant variant = Compile(Array.Empty<KeyValuePair<string, object>>(), null);
                lock (_sync)
                {
                    _variants.Add(variant);
                }

                XsltOutputSettings output = variant.Executable.OutputSettings;
                OutputSettings = new XmlWriterSettings
                {
                    Indent = output.Indent,
                    OmitXmlDeclaration = output.OmitXmlDeclaration,
                    Encoding = ResolveEncoding(output),
                    ConformanceLevel = ConformanceLevel.Auto,
                    CloseOutput = false,
                };
            }
            catch (XsltStaticException ex) when (ex.Errors.Count > 0 && ex.Errors.All(e => e.Code.Equals(XPathErrors.XPST0017)))
            {
                // The unknown functions are reported when a Transform has the extension objects (or fails to).
            }
        }

        public XsltExecutable GetExecutable(XsltArgumentList? arguments, XmlResolver? documentResolver)
        {
            List<KeyValuePair<string, object>> extensions = new List<KeyValuePair<string, object>>();
            if (arguments is not null)
            {
                foreach (string uri in _namespaces)
                {
                    object? target = arguments.GetExtensionObject(uri);
                    if (target is not null)
                    {
                        extensions.Add(new KeyValuePair<string, object>(uri, target));
                    }
                }
            }

            lock (_sync)
            {
                foreach (Variant variant in _variants)
                {
                    if (variant.Matches(extensions, documentResolver))
                    {
                        return variant.Executable;
                    }
                }

                Variant created = Compile(extensions.ToArray(), documentResolver);
                if (_variants.Count >= MaxVariants)
                {
                    _variants.RemoveAt(0);
                }

                _variants.Add(created);
                return created.Executable;
            }
        }

        private Variant Compile(KeyValuePair<string, object>[] extensions, XmlResolver? documentResolver)
        {
            RoleResolver resolver = new RoleResolver(_stylesheetResolver, documentResolver);
            Dictionary<string, IExtensionFunction> functions = new Dictionary<string, IExtensionFunction>(StringComparer.Ordinal);
            foreach (string uri in s_nodeSetNamespaces)
            {
                functions["{" + uri + "}node-set#1"] = new NodeSetFunction(uri);
            }

            foreach (KeyValuePair<string, object> extension in extensions)
            {
                foreach (ObjectMethodFunction function in ObjectMethodFunction.For(extension.Key, extension.Value))
                {
                    functions["{" + extension.Key + "}" + function.Name.LocalName + "#" + function.ArgumentTypes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)] = function;
                }
            }

            XsltCompilerOptions options = new XsltCompilerOptions
            {
                ResourceResolver = resolver,
                ExtensionFunctions = functions,
                AllowDocumentFunction = _enableDocumentFunction,
                BaseUri = _baseUri,
            };
            using XmlReader reader = _document.CreateReader();
            XsltExecutable executable = new XsltCompiler(options).Compile(reader, _baseUri);
            resolver.EndCompilation();
            return new Variant(executable, extensions, documentResolver);
        }
    }

    // An executable and what it was compiled with: the extension objects (by reference) and the document resolver.
    private sealed class Variant
    {
        private readonly KeyValuePair<string, object>[] _extensions;
        private readonly XmlResolver? _documentResolver;

        public Variant(XsltExecutable executable, KeyValuePair<string, object>[] extensions, XmlResolver? documentResolver)
        {
            Executable = executable;
            _extensions = extensions;
            _documentResolver = documentResolver;
        }

        public XsltExecutable Executable { get; }

        public bool Matches(List<KeyValuePair<string, object>> extensions, XmlResolver? documentResolver)
        {
            if (!ReferenceEquals(_documentResolver, documentResolver) || extensions.Count != _extensions.Length)
            {
                return false;
            }

            for (int i = 0; i < extensions.Count; i++)
            {
                if (!string.Equals(extensions[i].Key, _extensions[i].Key, StringComparison.Ordinal) || !ReferenceEquals(extensions[i].Value, _extensions[i].Value))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
