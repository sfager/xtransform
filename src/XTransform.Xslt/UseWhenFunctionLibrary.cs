// XSLT 2.0 §3.12 — the static context for use-when expressions.
// Only system-property, function-available and element-available may be called; no user
// variables, no context item, no focus.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using XTransform.Xdm;
using XTransform.Xdm.Iterators;
using XTransform.XPath;

namespace XTransform.Xslt;

/// <summary>
/// A function library that resolves exactly the three XSLT functions permitted in
/// <c>[xsl:]use-when</c> expressions and falls back to <see cref="BuiltInFunctionLibrary"/>
/// for pure XPath built-ins (e.g. <c>fn:true</c>, <c>fn:false</c>, string functions).
/// </summary>
internal sealed class UseWhenFunctionLibrary : FunctionLibrary
{
    /// <summary>Shared singleton instance.</summary>
    public static UseWhenFunctionLibrary Instance { get; } = new UseWhenFunctionLibrary();

    private readonly Dictionary<string, FunctionSignature> _xslt;

    private UseWhenFunctionLibrary()
    {
        _xslt = new Dictionary<string, FunctionSignature>(System.StringComparer.Ordinal);
        RegisterBound("system-property", 1, SeqStringOne(),
                 new[] { SeqStringOne() },
                 ns => (ctx, args) => new SingleItemIterator(XdmAtomicValue.String(
                     SystemFunctions.SystemProperty(args[0].FirstOrNull()?.GetStringValue() ?? string.Empty, ns))));
        RegisterBound("function-available", 1, SeqBoolOne(),
                 new[] { SeqStringOne() },
                 ns => (ctx, args) => new SingleItemIterator(XdmAtomicValue.Boolean(FunctionAvailable(args[0], arity: -1, ns))));
        RegisterBound("function-available", 2, SeqBoolOne(),
                 new[] { SeqStringOne(), SeqIntOne() },
                 ns => (ctx, args) => new SingleItemIterator(XdmAtomicValue.Boolean(
                     FunctionAvailable(args[0], arity: (int)((XdmAtomicValue)args[1].FirstOrNull()!).AsInt64(), ns))));
        RegisterBound("element-available", 1, SeqBoolOne(),
                 new[] { SeqStringOne() },
                 ns => (ctx, args) => new SingleItemIterator(XdmAtomicValue.Boolean(
                     SystemFunctions.ElementAvailable(args[0].FirstOrNull()?.GetStringValue() ?? string.Empty, ns))));
        RegisterBound("type-available", 1, SeqBoolOne(),
                 new[] { SeqStringOne() },
                 ns => (ctx, args) => new SingleItemIterator(XdmAtomicValue.Boolean(
                     SystemFunctions.TypeAvailable(args[0].FirstOrNull()?.GetStringValue() ?? string.Empty, ns))));
    }

    /// <inheritdoc/>
    public override bool TryResolve(QName name, int arity, out FunctionSignature? signature)
    {
        if (string.Equals(name.NamespaceUri, BuiltInFunctionLibrary.FnNamespace, System.StringComparison.Ordinal))
        {
            string key = name.LocalName + "#" + arity;
            if (_xslt.TryGetValue(key, out FunctionSignature? xsl))
            {
                signature = xsl;
                return true;
            }
        }

        // Fall back to pure XPath built-ins (fn:true, fn:false, fn:not, string functions …).
        return BuiltInFunctionLibrary.Instance.TryResolve(name, arity, out signature);
    }

    // ── function-available ───────────────────────────────────────────────────

    // function-available() reports the F&O functions of the stylesheet's own library that live outside the built-in one (fn:doc ...); the
    // XSLT functions (current, key, generate-id ...) are not part of the use-when static context (XSLT 2.0 §3.12).
    private static readonly XsltFunctionLibrary s_stylesheetFunctions = new XsltFunctionLibrary();

    private static bool Resolves(QName name, int arity) =>
        Instance.TryResolve(name, arity, out _)
        || (name.LocalName is "doc" or "doc-available" or "resolve-uri" or "static-base-uri" && s_stylesheetFunctions.TryResolve(name, arity, out _));

    // XSLT 2.0 §16.6.1 — reports whether the named function could be bound here.
    // For the use-when static context we only recognise the three allowed XSLT functions
    // and anything the built-in XPath library exposes.
    private static bool FunctionAvailable(XdmSequence nameArg, int arity, IStaticNamespaceResolver staticNamespaces)
    {
        string qname = nameArg.FirstOrNull()?.GetStringValue() ?? string.Empty;

        // XSLT 2.0 §16.6.1 (XTDE1400): the name must be a lexical QName whose prefix is bound where the call is.
        if (!SystemFunctions.TryResolveName(qname.Trim(), staticNamespaces, out _, out _))
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE1400,
                $"function-available: '{qname}' is not a lexical QName whose prefix is bound",
                SourceSpan.None);
        }

        // The spec says the function name is interpreted using the in-scope namespaces. We
        // don't have a resolver here; the caller is expected to pass a fully-qualified name
        // or use the fn: prefix. For P3-02, we accept unprefixed names as fn: and otherwise
        // require an explicit prefix that we resolve against known XSLT/fn namespaces.
        string ns;
        string local;
        int colon = qname.IndexOf(':');
        if (colon < 0)
        {
            ns = BuiltInFunctionLibrary.FnNamespace;
            local = qname;
        }
        else
        {
            string prefix = qname.Substring(0, colon);
            local = qname.Substring(colon + 1);
            ns = prefix switch
            {
                "fn" => BuiltInFunctionLibrary.FnNamespace,
                "xs" => BuiltInFunctionLibrary.XsNamespace,
                _ => string.Empty,
            };
        }

        QName fnName = new QName(ns, local);

        if (arity < 0)
        {
            // Try a reasonable range of arities 0..5 and report true if any match.
            for (int a = 0; a <= 5; a++)
            {
                if (Resolves(fnName, a))
                {
                    return true;
                }
            }

            return false;
        }

        return Resolves(fnName, arity);
    }

    // ── Registration helpers ─────────────────────────────────────────────────

    private void RegisterBound(string localName, int arity, SequenceType returnType,
                               SequenceType[] parameters, Func<IStaticNamespaceResolver, FunctionInvoker> bind)
    {
        QName name = new QName("fn", BuiltInFunctionLibrary.FnNamespace, localName);
        _xslt[localName + "#" + arity] = new FunctionSignature(
            name, arity, returnType, parameters.ToImmutableArray(),
            static (_, _) => throw new InvalidOperationException("Function needs its static context"))
        {
            BindStaticContext = bind,
        };
    }

    private void Register(string localName, int arity, SequenceType returnType,
                          SequenceType[] parameters, FunctionInvoker invoker)
    {
        QName name = new QName("fn", BuiltInFunctionLibrary.FnNamespace, localName);
        ImmutableArray<SequenceType> paramTypes = parameters.ToImmutableArray();
        _xslt[localName + "#" + arity] = new FunctionSignature(name, arity, returnType, paramTypes, invoker);
    }

    private static SequenceType SeqStringOne() =>
        new SequenceType(ItemType.Atomic(XdmTypeCode.String), Occurrence.ExactlyOne);

    private static SequenceType SeqBoolOne() =>
        new SequenceType(ItemType.Atomic(XdmTypeCode.Boolean), Occurrence.ExactlyOne);

    private static SequenceType SeqIntOne() =>
        new SequenceType(ItemType.Atomic(XdmTypeCode.Integer), Occurrence.ExactlyOne);
}
