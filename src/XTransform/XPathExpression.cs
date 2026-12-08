using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Xml;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.Xslt;

namespace XTransform;

/// <summary>
/// A compiled XPath 2.0 expression that can be evaluated against documents without a stylesheet.
/// Immutable and thread-safe: compile once, evaluate as often as needed, from any thread.
/// </summary>
/// <remarks>
/// Only the XPath 2.0 function library is available; XSLT functions such as <c>current()</c> and <c>key()</c> raise <c>XPST0017</c>.
/// There are no external variables.
/// </remarks>
public sealed class XPathExpression
{
    private readonly CompiledExpression _compiled;
    private readonly XPathEvaluatorOptions _options;

    private XPathExpression(string text, CompiledExpression compiled, XPathEvaluatorOptions options)
    {
        Text = text;
        _compiled = compiled;
        _options = options;
    }

    /// <summary>The expression text.</summary>
    public string Text { get; }

    /// <summary>Compiles <paramref name="expression"/> in the static context given by <paramref name="options"/>.</summary>
    /// <param name="expression">The XPath 2.0 expression.</param>
    /// <param name="options">The static context; none when <see langword="null"/>.</param>
    /// <returns>The compiled expression.</returns>
    /// <exception cref="XPathStaticException">A static error: <c>XPST0003</c> for a syntax error, <c>XPST0008</c>, <c>XPST0017</c>, <c>XPST0081</c> and so on. The location spans the offending part of <paramref name="expression"/>.</exception>
    public static XPathExpression Compile(string expression, XPathEvaluatorOptions? options = null)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (expression is null)
        {
            throw new ArgumentNullException(nameof(expression));
        }
#pragma warning restore CA1510

        XPathEvaluatorOptions effective = options ?? new XPathEvaluatorOptions();
        DictionaryNamespaceResolver namespaces = new DictionaryNamespaceResolver(
            WithPredeclaredPrefixes(effective.Namespaces),
            effective.DefaultElementNamespace ?? string.Empty);

        // XPath 2.0 §2.1.1: the expression is compiled once against the static context; it holds no run state.
        CompiledExpression compiled = XPathCompiler.ParseAndCompile(
            expression,
            SourceSpan.None,
            namespaces,
            BuiltInFunctionLibrary.Instance);
        return new XPathExpression(expression, compiled, effective);
    }

    /// <summary>
    /// Loads <paramref name="source"/> and builds a document node that can be passed to <see cref="Evaluate(XdmNode, CancellationToken)"/>
    /// for any number of expressions. The reader is used as given: the caller decides DTD processing and external resolution
    /// (<c>DtdProcessing.Prohibit</c> and a null <see cref="XmlReaderSettings.XmlResolver"/> are the safe choices for untrusted input).
    /// </summary>
    /// <param name="source">The XML source; read to its end and left open.</param>
    /// <param name="options">Only <see cref="XPathEvaluatorOptions.RecordSourcePositions"/> is used.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="XmlException">The source is not well-formed.</exception>
    public static XdmNode LoadDocument(XmlReader source, XPathEvaluatorOptions? options = null)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
#pragma warning restore CA1510

        TinyTree tree = TinyTreeBuilder.Load(source, new NamePool(), null, options?.RecordSourcePositions ?? false);
        return new XdmNode(NodeHandle.ForNode(tree, 0));
    }

    /// <summary>Loads <paramref name="source"/> and evaluates the expression with its document node as the context item; see the overload with a cancellation token.</summary>
    /// <param name="source">The XML source; left open.</param>
    /// <returns>The result sequence.</returns>
    public XPathResult Evaluate(XmlReader source) => Evaluate(source, CancellationToken.None);

    /// <summary>Evaluates the expression with <paramref name="contextNode"/> as the context item; see the overload with a cancellation token.</summary>
    /// <param name="contextNode">A node loaded with <see cref="LoadDocument"/>.</param>
    /// <returns>The result sequence.</returns>
    public XPathResult Evaluate(XdmNode contextNode) => Evaluate(contextNode, CancellationToken.None);

    /// <summary>
    /// Loads <paramref name="source"/> (see <see cref="LoadDocument"/>) and evaluates the expression with its document node as the context item.
    /// Source positions are recorded when the options given to <see cref="Compile"/> ask for them.
    /// </summary>
    /// <param name="source">The XML source; left open.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>The result sequence.</returns>
    /// <exception cref="XmlException">The source is not well-formed.</exception>
    /// <exception cref="XPathDynamicException">A dynamic error: <c>XPTY0004</c>, <c>FORG0001</c>, <c>FODC0002</c> and so on.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public XPathResult Evaluate(XmlReader source, CancellationToken cancellationToken) =>
        Evaluate(LoadDocument(source, _options), cancellationToken);

    /// <summary>Evaluates the expression with <paramref name="contextNode"/> as the context item.</summary>
    /// <param name="contextNode">A node loaded with <see cref="LoadDocument"/>, or any node of a result.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>The result sequence.</returns>
    /// <exception cref="XPathDynamicException">A dynamic error: <c>XPTY0004</c>, <c>FORG0001</c>, <c>FODC0002</c> and so on.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public XPathResult Evaluate(XdmNode contextNode, CancellationToken cancellationToken)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (contextNode is null)
        {
            throw new ArgumentNullException(nameof(contextNode));
        }
#pragma warning restore CA1510

        // XPath 2.0 §2.1.2: the dynamic context holds the context item, the run's date and time, and the documents fn:doc can reach.
        string? baseUri = _options.BaseUri?.AbsoluteUri;
        RunState run = new RunState(cancellationToken)
        {
            StaticBaseUri = baseUri,
            Documents = new XPathDocumentSource(
                _options.ResourceResolver ?? FileSystemResourceResolver.Instance,
                contextNode.Handle.Tree.NamePool,
                baseUri),
        };
        DynamicContext context = DynamicContext.Root(run)
            .WithContextItem(contextNode, 1, 1)
            .WithFrame(_compiled.SlotCount);

        Stopwatch timer = Stopwatch.StartNew();
        List<XdmItem> items = new List<XdmItem>();
        IXdmIterator iterator = _compiled.Root.Iterate(context);
        XdmItem? item;
        while ((item = iterator.Next()) is not null)
        {
            run.Cancellation.ThrowIfCancellationRequested();
            items.Add(item);
        }

        timer.Stop();

        XPathResultItem[] result = new XPathResultItem[items.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = XPathResultItem.Create(items[i]);
        }

        return new XPathResult(result, timer.Elapsed);
    }

    // XPath 2.0 §2.1.1: xs, xsi, fn and local are bound in every static context (xml is bound by the resolver); the caller's bindings win.
    private static Dictionary<string, string> WithPredeclaredPrefixes(IReadOnlyDictionary<string, string>? supplied)
    {
        Dictionary<string, string> prefixes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["xs"] = "http://www.w3.org/2001/XMLSchema",
            ["xsi"] = "http://www.w3.org/2001/XMLSchema-instance",
            ["fn"] = "http://www.w3.org/2005/xpath-functions",
            ["local"] = "http://www.w3.org/2005/xquery-local-functions",
        };
        if (supplied is not null)
        {
            foreach (KeyValuePair<string, string> binding in supplied)
            {
                prefixes[binding.Key] = binding.Value;
            }
        }

        return prefixes;
    }
}
