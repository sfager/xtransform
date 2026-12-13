// One transformation run. Not thread-safe; create one per run from XsltExecutable.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using XTransform.Xdm;
using XTransform.Xslt;

namespace XTransform;

/// <summary>
/// Runs an <see cref="XsltExecutable"/> against an input document. Cheap to create, not
/// thread-safe, and reusable for consecutive runs.
/// </summary>
public sealed class XsltTransformer
{
    private readonly CompiledStylesheet _compiled;
    private readonly IResourceResolver _resolver;
    private readonly Dictionary<QName, XdmSequence> _parameters = new Dictionary<QName, XdmSequence>();

    private readonly bool _debugging;

    internal XsltTransformer(CompiledStylesheet compiled, IResourceResolver resolver, bool debugging = false)
    {
        _debugging = debugging;
        _compiled = compiled;
        _resolver = resolver;
    }

    /// <summary>The mode to start in; default mode when <see langword="null"/>.</summary>
    public QName? InitialMode { get; set; }

    /// <summary>A named template to start from instead of applying templates to the input.</summary>
    public QName? InitialTemplate { get; set; }

    /// <summary>The base URI of the source document when it is given as a stream, which has none of its own; it is the document's base URI and document URI.</summary>
    public Uri? InputBaseUri { get; set; }

    /// <summary>Base URI against which a relative <c>href</c> of <c>xsl:result-document</c> resolves; the current directory when <see langword="null"/>.</summary>
    public Uri? BaseOutputUri { get; set; }

    /// <summary>Receives the output of <c>xsl:message</c>; messages are discarded when <see langword="null"/>. A message with <c>terminate="yes"</c> is delivered before the run ends with <c>XTMM9000</c>.</summary>
    public Action<XsltMessage>? MessageListener { get; set; }

    /// <summary>Told when each template and function body starts and ends; nothing is traced when <see langword="null"/>. Called on the thread that runs the transformation.</summary>
    internal IXsltTraceListener? TraceListener { get; set; }

    /// <summary>Asked before each instruction runs, so a host can pause, inspect and step; only for a stylesheet compiled with <see cref="XsltCompilerOptions.EnableDebugging"/>. Called on the thread that runs the transformation.</summary>
    /// <exception cref="InvalidOperationException">A run was started with a debugger but the stylesheet was not compiled with debugging enabled.</exception>
    internal IXsltDebugger? Debugger { get; set; }

    /// <summary>Destination for the secondary result documents of <c>xsl:result-document</c>; without one they are discarded and a warning is added to <see cref="Warnings"/>.</summary>
    public IResultDocumentHandler? ResultDocumentHandler { get; set; }

    /// <summary>The non-fatal diagnostics of the most recent run, such as a result document discarded for want of a handler; replaced at the start of each run.</summary>
    public IReadOnlyList<Diagnostic> Warnings { get; private set; } = Array.Empty<Diagnostic>();

    // Serialize the principal result as unindented XML whatever the stylesheet's output method and indent setting; the conformance harness
    // compares the result tree, which indentation would change by adding white space.
    internal bool ForceXmlPrincipal { get; set; }

    /// <summary>Maximum template call depth before <c>XTDE0810</c>; default 10,000.</summary>
    public int MaxRecursionDepth { get; set; } = XsltRunState.DefaultMaxRecursionDepth;

    /// <summary>Supplies a value for a global <c>xsl:param</c>.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentException">The stylesheet declares no global parameter of that name.</exception>
    public void SetParameter(QName name, XdmSequence value)
    {
        Require(value, nameof(value));

        if (!_compiled.Declarations.GlobalVariables.TryGetValue(name, out GlobalVariableDecl? decl) || !decl.IsParam)
        {
            throw new ArgumentException(
                $"The stylesheet declares no global xsl:param named '{name.ClarkName}'",
                nameof(name));
        }

        _parameters[name] = value;
    }

    /// <summary>Supplies a single-item value for a global <c>xsl:param</c>.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="value">The value.</param>
    public void SetParameter(QName name, XdmItem value)
    {
        Require(value, nameof(value));
        SetParameter(name, XdmSequence.Of(value));
    }

    /// <summary>Transforms the XML in <paramref name="input"/>, writing the principal result to <paramref name="output"/> per <c>xsl:output</c>.</summary>
    /// <param name="input">The source document (left open), or <see langword="null"/> to start from <see cref="InitialTemplate"/>.</param>
    /// <param name="output">The destination; left open.</param>
    public void Transform(Stream? input, Stream output) =>
        TransformStreams(input, output, CancellationToken.None);

    // Synchronous, cancellable variant for the conformance harness (which supplies its own big-stack thread).
    internal void Transform(Stream? input, Stream output, CancellationToken cancellationToken) =>
        TransformStreams(input, output, cancellationToken);

    /// <summary>Transforms <paramref name="input"/>, writing the result to <paramref name="output"/> per <c>xsl:output</c> (the writer's own encoding applies).</summary>
    /// <param name="input">The source document reader, or <see langword="null"/> to start from <see cref="InitialTemplate"/>.</param>
    /// <param name="output">The destination writer.</param>
    public void Transform(XmlReader? input, TextWriter output) => Transform(input, output, CancellationToken.None);

    /// <summary>Like <see cref="Transform(XmlReader, TextWriter)"/>, and stops when <paramref name="cancellationToken"/> is cancelled.</summary>
    /// <param name="input">The source document reader, or <see langword="null"/> to start from <see cref="InitialTemplate"/>.</param>
    /// <param name="output">The destination writer.</param>
    /// <param name="cancellationToken">Cancels the run; it then throws <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public void Transform(XmlReader? input, TextWriter output, CancellationToken cancellationToken)
    {
        Require(output, nameof(output));
        Execute(input, (pool, settings) => OutputEmitterFactory.Create(settings, output, pool), serializing: true, cancellationToken: cancellationToken);
    }

    /// <summary>Transforms <paramref name="input"/> into <paramref name="output"/>; the writer's settings, not <c>xsl:output</c>, govern formatting.</summary>
    /// <param name="input">The source document reader, or <see langword="null"/> to start from <see cref="InitialTemplate"/>.</param>
    /// <param name="output">The destination writer.</param>
    public void Transform(XmlReader? input, XmlWriter output)
    {
        Require(output, nameof(output));
        Execute(input, (pool, _) => OutputEmitterFactory.CreateForXmlWriter(output, pool), serializing: false, cancellationToken: CancellationToken.None);
    }

    /// <summary>Transforms and returns the raw result sequence instead of serialising it.</summary>
    /// <param name="input">The source document, or <see langword="null"/> to start from <see cref="InitialTemplate"/>.</param>
    /// <returns>The result sequence.</returns>
    public XdmSequence TransformToSequence(XmlReader? input)
    {
        SequenceResultReceiver? receiver = null;
        Execute(
            input,
            (pool, _) =>
            {
                receiver = new SequenceResultReceiver(pool, principalResult: true);
                return receiver;
            },
            serializing: false,
            cancellationToken: CancellationToken.None);
        return receiver!.ToSequence();
    }

    /// <summary>Asynchronous <see cref="Transform(Stream, Stream)"/> that stops when <paramref name="cancellationToken"/> is cancelled.</summary>
    /// <param name="input">The source document (left open), or <see langword="null"/> to start from <see cref="InitialTemplate"/>.</param>
    /// <param name="output">The destination; left open.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when the transformation has finished.</returns>
    public Task TransformAsync(Stream? input, Stream output, CancellationToken cancellationToken = default)
    {
        Require(output, nameof(output));
        return Task.Run(() => TransformStreams(input, output, cancellationToken), cancellationToken);
    }

    // ── Core ────────────────────────────────────────────────────────────────

    private void TransformStreams(Stream? input, Stream output, CancellationToken cancellationToken)
    {
        Require(output, nameof(output));
        using XmlReader? reader = input is null ? null : XsltInput.CreateReader(input, InputBaseUri?.AbsoluteUri);
        Execute(reader, (pool, settings) => OutputEmitterFactory.Create(settings, output, pool), serializing: true, cancellationToken: cancellationToken);
    }

    private void Execute(XmlReader? input, Func<NamePool, XsltOutputSettings, IResultReceiver> createSink, bool serializing, CancellationToken cancellationToken)
    {
        if (input is null && InitialTemplate is null)
        {
            throw new InvalidOperationException("Supply an input document or set InitialTemplate before transforming");
        }

        if (Debugger is not null && !_debugging)
        {
            throw new InvalidOperationException("Compile the stylesheet with XsltCompilerOptions.EnableDebugging to run it under a debugger");
        }

        Warnings = Array.Empty<Diagnostic>();
        NamePool pool = new NamePool();
        XdmNode? document = input is null ? null : XsltInput.Load(input, pool, _compiled.Declarations.Whitespace);
        DeferredPrincipalReceiver sink = new DeferredPrincipalReceiver(
            settings => createSink(pool, ForceXmlPrincipal ? settings.WithMethod(settings.Method is "html" or "xhtml" ? "xml" : settings.Method, indent: false) : settings),
            _compiled.PrincipalOutput,
            pool,
            xhtmlDefault: !IsBackwardsCompatible());
        try
        {
            Warnings = XsltRunner.Transform(
                _compiled,
                document,
                sink,
                pool,
                _parameters.Count == 0 ? null : ParametersInPool(pool),
                _resolver,
                cancellationToken,
                MaxRecursionDepth,
                InitialMode,
                InitialTemplate,
                CreateHooks(sink, serializing));
        }
        finally
        {
            sink.Dispose();
        }
    }

    // A node a caller built (or read) with another name pool is copied into this run's pool; a run keeps all its trees in one pool.
    private Dictionary<QName, XdmSequence> ParametersInPool(NamePool pool)
    {
        Dictionary<QName, XdmSequence> result = new Dictionary<QName, XdmSequence>(_parameters.Count);
        foreach (KeyValuePair<QName, XdmSequence> parameter in _parameters)
        {
            result[parameter.Key] = ForeignNodeImporter.Import(parameter.Value, pool);
        }

        return result;
    }

    // A version 1.0 stylesheet keeps XML as the default method for an XHTML result (XSLT 2.0 §20.1).
    private bool IsBackwardsCompatible() =>
        double.TryParse(_compiled.Assembly.Modules[0].Module.DeclaredVersion, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double version) && version < 2.0;

    private XsltRunHooks CreateHooks(DeferredPrincipalReceiver principal, bool serializing)
    {
        Action<XsltMessage>? listener = MessageListener;
        IResultDocumentHandler? handler = ResultDocumentHandler;
        IXsltTraceListener? tracer = TraceListener;
        IXsltDebugger? debugger = Debugger;
        return new XsltRunHooks
        {
            DebugStep = debugger is null ? null : (run, context, location, staticContext) => debugger.BeforeInstruction(new XsltDebugState(run, context, location, staticContext)) == XsltDebugAction.Continue,
            TraceEntered = tracer is null ? null : e => tracer.Entered(ToFrame(e)),
            TraceLeft = tracer is null ? null : e => tracer.Left(ToFrame(e)),
            BaseOutputUri = BaseOutputUri,
            RawOutput = serializing,
            ChangePrincipalSettings = principal.TryChangeSettings,
            MessageSink = listener is null
                ? null
                : (text, content, terminate, location) => listener(new XsltMessage(text, content, terminate, location)),
            OpenResultDocument = handler is null ? null : handler.Open,
            CloseResultDocument = handler is null ? null : handler.Close,
        };
    }

    private static XsltTraceFrame ToFrame(XsltTraceEvent e) =>
        new XsltTraceFrame(e.Kind == XsltTraceKind.Function ? XsltTraceFrameKind.Function : XsltTraceFrameKind.Template, e.Name, e.Match, e.Location, e.CallSite, e.Depth);

    private static void Require(object? value, string name)
    {
        if (value is null)
        {
            throw new ArgumentNullException(name);
        }
    }
}
