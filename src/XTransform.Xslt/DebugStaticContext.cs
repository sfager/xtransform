// The static context of one instruction of a stylesheet compiled for debugging, so that a debugger can compile and run an XPath
// expression "as if it were written there": the instruction's namespaces, the stylesheet's functions and the variables in scope.

using System.Collections.Concurrent;
using System.Collections.Generic;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.Xslt.Instructions;

namespace XTransform.Xslt;

/// <summary>What an expression typed at a paused step is compiled against. Immutable apart from the cache; shared by every run.</summary>
internal sealed class DebugStaticContext
{
    /// <summary>The most items <see cref="Evaluate"/> returns.</summary>
    public const int MaxItems = 1000;

    private readonly StylesheetElement _element;
    private readonly FunctionLibrary _functions;
    private readonly QName[] _names;
    private readonly ConcurrentDictionary<string, BoundExpression> _cache = new ConcurrentDictionary<string, BoundExpression>(System.StringComparer.Ordinal);

    /// <summary>Initializes the context.</summary>
    /// <param name="element">The instruction's element: its in-scope namespaces, default namespace, compatibility mode and collation apply.</param>
    /// <param name="functions">The stylesheet's function library.</param>
    /// <param name="names">The variables in scope before the instruction runs (copied).</param>
    public DebugStaticContext(StylesheetElement element, FunctionLibrary functions, IReadOnlyList<QName> names)
    {
        _element = element;
        _functions = functions;
        _names = new QName[names.Count];
        for (int i = 0; i < _names.Length; i++)
        {
            _names[i] = names[i];
        }
    }

    /// <summary>Evaluates <paramref name="expression"/> at the paused step.</summary>
    /// <param name="expression">The XPath 2.0 expression.</param>
    /// <param name="context">The dynamic context of the step.</param>
    /// <param name="run">The run.</param>
    /// <returns>Its value, truncated to <see cref="MaxItems"/> items.</returns>
    public XdmSequence Evaluate(string expression, DynamicContext context, XsltRunState run)
    {
        BoundExpression bound = Compile(expression);
        List<XdmItem> items = new List<XdmItem>();
        IXdmIterator iterator = bound.Iterate(context, run);
        XdmItem? item;
        while (items.Count < MaxItems && (item = iterator.Next()) is not null)
        {
            context.CheckCancellation();
            items.Add(item);
        }

        return items.Count == 0 ? XdmSequence.Empty : XdmSequence.Of(items.ToArray());
    }

    /// <summary>Evaluates <paramref name="expression"/> and takes its effective boolean value.</summary>
    /// <param name="expression">The XPath 2.0 expression.</param>
    /// <param name="context">The dynamic context of the step.</param>
    /// <param name="run">The run.</param>
    /// <returns>The effective boolean value.</returns>
    public bool EvaluateBoolean(string expression, DynamicContext context, XsltRunState run) =>
        Compile(expression).EffectiveBooleanValue(context, run);

    // A compile that fails is not cached, so the error is raised again on the next try.
    private BoundExpression Compile(string expression)
    {
        if (_cache.TryGetValue(expression, out BoundExpression? cached))
        {
            return cached;
        }

        NamespaceBindingsResolver resolver = new NamespaceBindingsResolver(
            _element.InScopeNamespaces,
            defaultElementNamespace: _element.XPathDefaultNamespace,
            defaultFunctionNamespace: BuiltInFunctionLibrary.FnNamespace);
        Dictionary<QName, SequenceType> externals = new Dictionary<QName, SequenceType>(_names.Length);
        foreach (QName name in _names)
        {
            externals[name] = SequenceType.AnySequence;
        }

        CompiledExpression compiled = XPathCompiler.ParseAndCompile(
            expression, _element.Location, resolver, _functions, externals, _element.BackwardsCompatible, _element.DefaultCollationUri);
        BoundExpression bound = new BoundExpression(compiled.Root, compiled.SlotCount, new List<QName>(_names), compiled.UsedExternalSlots);
        return _cache.GetOrAdd(expression, bound);
    }
}
