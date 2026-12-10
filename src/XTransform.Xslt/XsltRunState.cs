// XSLT-specific run state layered over the XPath RunState: template call stack,
// recursion-depth counter, link to the CompiledStylesheet.

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using XTransform.Serialization;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.XPath.Ast;

namespace XTransform.Xslt;

/// <summary>
/// Per-transformation mutable state: template call stack for diagnostics, recursion-depth
/// counter, and a back-reference to the <see cref="CompiledStylesheet"/>. Not thread-safe —
/// one instance per transformation.
/// </summary>
internal sealed class XsltRunState
{
    /// <summary>Default stack-depth ceiling; mirrors <c>XsltTransformer.MaxRecursionDepth</c>.</summary>
    public const int DefaultMaxRecursionDepth = 10_000;

    private int _depth;
    private QName _currentMode = DeclarationCollector.DefaultMode;
    private readonly List<KeyValuePair<QName, XdmSequence>> _variableStack = new List<KeyValuePair<QName, XdmSequence>>();

    /// <summary>Initializes a run state.</summary>
    public XsltRunState(
        CompiledStylesheet stylesheet,
        RunState xpathRun,
        NamePool namePool,
        int maxRecursionDepth = DefaultMaxRecursionDepth)
    {
        Stylesheet = stylesheet;
        XPathRun = xpathRun;
        NamePool = namePool;
        MaxRecursionDepth = maxRecursionDepth;
    }

    /// <summary>The compiled stylesheet being executed.</summary>
    public CompiledStylesheet Stylesheet { get; }

    /// <summary>Name pool shared with the receiver chain; used by output instructions to allocate name codes.</summary>
    public NamePool NamePool { get; }

    /// <summary>The match whose groups <c>regex-group()</c> reads: set while an xsl:matching-substring body runs, null elsewhere.</summary>
    public System.Text.RegularExpressions.Match? CurrentRegexMatch { get; set; }

    /// <summary>The template rule being evaluated (the <c>current template rule</c> of XSLT 2.0 §6.7); null outside any rule, and inside a stylesheet function.</summary>
    internal TemplateRule? CurrentRule { get; set; }

    /// <summary>The tunnel parameters in effect: those passed with tunnel="yes" by the calls that led to the current template (XSLT 2.0 §10.1.2).</summary>
    internal IReadOnlyDictionary<QName, XdmSequence> TunnelParameters { get; set; } = EmptyTunnel;

    internal static readonly IReadOnlyDictionary<QName, XdmSequence> EmptyTunnel = new Dictionary<QName, XdmSequence>();

    /// <summary>The group <c>current-group()</c> returns: set while the body of an xsl:for-each-group runs, null elsewhere (§14.1).</summary>
    public IReadOnlyList<XdmItem>? CurrentGroup { get; set; }

    /// <summary>The key <c>current-grouping-key()</c> returns: null for group-starting-with / group-ending-with and outside a group (§14.2).</summary>
    public XdmAtomicValue? CurrentGroupingKey { get; set; }

    /// <summary>The host's message and result-document destinations; never null.</summary>
    public XsltRunHooks Hooks { get; set; } = new XsltRunHooks();

    /// <summary>
    /// Greater than zero while a sequence constructor is evaluated to build a temporary tree or a string (the content of a variable,
    /// attribute, comment, message, sort key or function): xsl:result-document is an error there, XTDE1480 (XSLT 2.0 §19.1).
    /// </summary>
    public int TemporaryOutputDepth { get; set; }

    /// <summary>True while the content of an <c>xsl:result-document</c> is written, which is always serialized.</summary>
    public bool RawOutputInResultDocument { get; set; }

    /// <summary>True when text with <c>disable-output-escaping</c> reaches a serializer: not in a temporary tree, and the result is serialized.</summary>
    public bool RawOutputAllowed => TemporaryOutputDepth == 0 && (RawOutputInResultDocument || Hooks.RawOutput);

    /// <summary>The receiver of the principal result tree; the target of an xsl:result-document without an href.</summary>
    public SequenceNormalizer? PrincipalReceiver { get; set; }

    /// <summary>The content count of the principal receiver when an xsl:result-document without an href finished writing it; content added later is a second tree (XTDE1490).</summary>
    public int PrincipalContentAfterResultDocument { get; set; }

    /// <summary>The URIs written so far by xsl:result-document, absolute; the principal result's is the empty string (XTDE1490).</summary>
    public HashSet<string> ResultDocumentUris { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Non-fatal diagnostics raised while running, reported to the host after the run.</summary>
    public List<Diagnostic> Warnings { get; } = new List<Diagnostic>();

    /// <summary>The underlying XPath run state (current-dateTime, cancellation, timezone).</summary>
    public RunState XPathRun { get; }

    /// <summary>The ceiling at which <see cref="EnterTemplate"/> throws <c>XTDE0810</c>.</summary>
    public int MaxRecursionDepth { get; }

    /// <summary>Current depth of the template / function call stack.</summary>
    public int Depth => _depth;

    /// <summary>The template call stack (bottom = first entered, top = currently executing).</summary>
    public List<TemplateFrame> CallStack { get; } = new List<TemplateFrame>();

    /// <summary>The mode currently being executed (used by <c>xsl:apply-templates mode="#current"</c>).</summary>
    public QName CurrentMode
    {
        get => _currentMode;
        set => _currentMode = value;
    }


    /// <summary>
    /// Raises <c>XTDE0810</c> when the thread's stack is nearly used up. The depth limit alone does not protect a caller whose
    /// thread has a small stack (a function call is not counted, and a frame of a deep expression is large), and a stack
    /// overflow ends the process instead of failing one transformation.
    /// </summary>
    public static void EnsureStack(SourceSpan callSite)
    {
        try
        {
            System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        }
        catch (InsufficientExecutionStackException)
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE0810,
                "The recursion is too deep for the stack of this thread; run the transformation on a thread with a larger stack or reduce the depth",
                callSite);
        }
    }
    /// <summary>
    /// Pushes a template frame. Raises <c>XTDE0810</c> when the depth would exceed the ceiling.
    /// </summary>
    public void EnterTemplate(TemplateDecl template, SourceSpan callSite)
    {
        EnsureStack(callSite);
        if (_depth >= MaxRecursionDepth)
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE0810,
                $"Template recursion depth exceeded {MaxRecursionDepth} frames (template '{template.Element.Name.LocalName}')",
                callSite);
        }

        CallStack.Add(new TemplateFrame(template, callSite));
        _depth++;
    }

    /// <summary>Pops the top template frame.</summary>
    public void LeaveTemplate()
    {
        if (CallStack.Count > 0)
        {
            CallStack.RemoveAt(CallStack.Count - 1);
        }

        if (_depth > 0)
        {
            _depth--;
        }
    }

    // ── Variable scope ─────────────────────────────────────────────────────

    /// <summary>Marker used by <see cref="PushVariable"/>/<see cref="RestoreVariablesTo"/> to bound a scope.</summary>
    public int VariableScopeMarker => _variableStack.Count;

    /// <summary>Pushes a variable binding onto the stack. Later lookups see this value until it is popped.</summary>
    public void PushVariable(QName name, XdmSequence value)
    {
        _variableStack.Add(new KeyValuePair<QName, XdmSequence>(name, value));
    }

    private int _variableFloor;

    /// <summary>The depth below which local variables are hidden (see <see cref="HideLocalVariables"/>).</summary>
    public int VariableFloor => _variableFloor;

    /// <summary>Hides the local variables bound so far (a global-only scope, as in an attribute set); returns the value to give back to <see cref="RestoreLocalVariables"/>.</summary>
    public int HideLocalVariables()
    {
        int previous = _variableFloor;
        _variableFloor = _variableStack.Count;
        return previous;
    }

    /// <summary>Makes the local variables hidden by <see cref="HideLocalVariables"/> visible again.</summary>
    public void RestoreLocalVariables(int previous) => _variableFloor = previous;

    /// <summary>Pops every binding added after <paramref name="marker"/>.</summary>
    public void RestoreVariablesTo(int marker)
    {
        while (_variableStack.Count > marker)
        {
            _variableStack.RemoveAt(_variableStack.Count - 1);
        }
    }

    /// <summary>Greater than zero while a debugger's expression is being evaluated: the debugger is not asked about the instructions that run then.</summary>
    public int DebugSuppressDepth { get; set; }

    /// <summary>The variables an expression at this point can see: locals innermost first (a shadowed one is left out), then evaluated globals.</summary>
    public List<VisibleVariable> VisibleVariables()
    {
        List<VisibleVariable> result = new List<VisibleVariable>();
        HashSet<QName> seen = new HashSet<QName>();
        for (int i = _variableStack.Count - 1; i >= _variableFloor; i--)
        {
            if (seen.Add(_variableStack[i].Key))
            {
                result.Add(new VisibleVariable(_variableStack[i].Key, _variableStack[i].Value, false));
            }
        }

        foreach (KeyValuePair<QName, XdmSequence> global in Globals)
        {
            if (seen.Add(global.Key))
            {
                result.Add(new VisibleVariable(global.Key, global.Value, true));
            }
        }

        return result;
    }

    /// <summary>Lazily-cached global variable values, keyed by expanded name.</summary>
    public Dictionary<QName, XdmSequence> Globals { get; } = new Dictionary<QName, XdmSequence>();

    /// <summary>Global variables currently being evaluated; used for XTDE0640 cycle detection.</summary>
    public HashSet<QName> GlobalsInProgress { get; } = new HashSet<QName>();

    /// <summary>External parameter overrides supplied by the caller (consumed by the global evaluator).</summary>
    public Dictionary<QName, XdmSequence> ExternalParameters { get; } = new Dictionary<QName, XdmSequence>();

    // ── Documents and resolver ─────────────────────────────────────────────

    /// <summary>Resource resolver used by fn:document / fn:doc. Nullable — falls back to the default file-system resolver.</summary>
    public IResourceResolver? Resolver { get; set; }

    /// <summary>Document cache keyed by resolved absolute URI string.</summary>
    public Dictionary<string, XdmNode> DocumentCache { get; } =
        new Dictionary<string, XdmNode>(System.StringComparer.Ordinal);

    /// <summary>
    /// Loads the document at <paramref name="uriString"/> via <see cref="Resolver"/>, caching
    /// the result. Returns <see langword="null"/> when the resource cannot be retrieved —
    /// callers must decide whether that's an error (fn:document / fn:doc) or a false result
    /// (fn:doc-available).
    /// </summary>
    public XdmNode? LoadDocument(string uriString) => LoadDocument(uriString, null);

    /// <summary>
    /// Loads the document that <paramref name="uriString"/> names, a relative reference being resolved against
    /// <paramref name="baseUri"/> (XSLT 2.0 §16.1). A fragment identifier is dropped. Null when there is no absolute URI
    /// to load or the resource cannot be read.
    /// </summary>
    public XdmNode? LoadDocument(string uriString, string? baseUri)
    {
        if (uriString is null)
        {
            return null;
        }

        // An empty reference is the base URI itself: document('') is the stylesheet module.
        int hash = uriString.IndexOf('#');
        if (hash >= 0)
        {
            uriString = uriString.Substring(0, hash);
        }

        Uri uri;
        try
        {
            if (!Uri.TryCreate(uriString, UriKind.Absolute, out Uri? absolute))
            {
                if (baseUri is null || !Uri.TryCreate(baseUri, UriKind.Absolute, out Uri? baseResult)
                    || !Uri.TryCreate(baseResult, uriString, out absolute))
                {
                    return null;
                }
            }

            uri = absolute;
            uriString = uri.AbsoluteUri;
        }
        catch (UriFormatException)
        {
            return null;
        }

        if (DocumentCache.TryGetValue(uriString, out XdmNode? cached))
        {
            return cached;
        }

        IResourceResolver resolver = Resolver ?? FileSystemResourceResolver.Instance;
        Stream? stream;
        try
        {
            stream = resolver.Open(uri);
        }
        catch
        {
            return null;
        }

        if (stream is null)
        {
            return null;
        }

        try
        {
            using (stream)
            using (XmlReader reader = XsltInput.CreateReader(stream, uriString))
            {
                // Documents loaded by doc() / document() are source documents: xsl:strip-space applies (§4.3).
                WhitespaceTable whitespace = Stylesheet.Declarations.Whitespace;
                TinyTree tree = TinyTreeBuilder.Load(reader, NamePool, whitespace.HasStripRules ? whitespace.ShouldStrip : null);
                XdmNode doc = new XdmNode(NodeHandle.ForNode(tree, 0));
                DocumentCache[uriString] = doc;
                return doc;
            }
        }
        catch
        {
            return null;
        }
    }

    // ── Keys ────────────────────────────────────────────────────────────────

    private readonly Dictionary<KeyIndexKey, KeyIndex> _keyIndexes =
        new Dictionary<KeyIndexKey, KeyIndex>();

    private readonly HashSet<KeyIndexKey> _keysInProgress = new HashSet<KeyIndexKey>();

    /// <summary>
    /// Returns the per-document key index for <paramref name="keyName"/>, building it on first
    /// access. The index is scoped to the document that owns <paramref name="tree"/>.
    /// </summary>
    public KeyIndex GetOrBuildKeyIndex(TinyTree tree, QName keyName, IReadOnlyList<KeyDecl> decls, DynamicContext context)
    {
        KeyIndexKey key = new KeyIndexKey(tree.TreeId, keyName);
        if (_keyIndexes.TryGetValue(key, out KeyIndex? existing))
        {
            return existing;
        }

        // XSLT 2.0 §16.3.3: a key whose definition depends on itself is a circularity (XTDE0640).
        if (!_keysInProgress.Add(key))
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE0640,
                $"Circular reference: the definition of key '{keyName.ClarkName}' depends on itself",
                decls[0].Location);
        }

        try
        {
            XdmCollation? keyCollation = decls[0].CollationUri.Length > 0 && XdmCollation.TryGet(decls[0].CollationUri, out XdmCollation named) && !named.IsCodepoint ? named : null;
            KeyIndex index = new KeyIndex(keyCollation);
            foreach (KeyDecl decl in decls)
            {
                AddToKeyIndex(index, tree, decl, context);
            }

            _keyIndexes[key] = index;
            return index;
        }
        finally
        {
            _keysInProgress.Remove(key);
        }
    }

    // Adds the nodes selected by one xsl:key declaration; several declarations of a name combine (§16.3).
    private static void AddToKeyIndex(KeyIndex index, TinyTree tree, KeyDecl decl, DynamicContext context)
    {
        NamespaceBindingsResolver resolver = new NamespaceBindingsResolver(
            decl.Element.InScopeNamespaces,
            defaultElementNamespace: decl.Element.XPathDefaultNamespace,
            defaultFunctionNamespace: BuiltInFunctionLibrary.FnNamespace);

        // The pattern was parsed and its predicates compiled when the stylesheet was compiled.
        PatternAst pattern =
            ((XsltRunState)context.Run.Tag!).Stylesheet.PatternPredicates.GetKeyPattern(decl)
            ?? XPathParser.ParsePattern(decl.MatchPattern, decl.Location, resolver);
        XsltRunState run = (XsltRunState)context.Run.Tag!;

        // Walk every node in the tree, each element followed by its attributes (document order); nodes matching the pattern contribute to the index.
        bool hasAttributes = tree.AttributeCount > 0;
        for (int i = 0; i < tree.NodeCount; i++)
        {
            XdmNode node = new XdmNode(NodeHandle.ForNode(tree, i));
            AddIfMatching(node);
            if (hasAttributes && node.NodeKind == XdmNodeKind.Element)
            {
                foreach (XdmNode attribute in node.Axis(Axis.Attribute))
                {
                    AddIfMatching(attribute);
                }
            }
        }

        void AddIfMatching(XdmNode node)
        {
            if (!PatternMatcher.Matches(pattern, node, context))
            {
                return;
            }

            DynamicContext itemCtx = context.WithCurrentItem(node, 1, 1);
            IXdmIterator iter = decl.UseCompiled is not null
                ? decl.UseCompiled.Prepare(itemCtx, run) is { } prepared ? decl.UseCompiled.Root.Iterate(prepared) : XTransform.Xdm.Iterators.EmptyIterator.Instance
                : decl.UseBody!.Evaluate(itemCtx, run).GetIterator();
            XdmItem? value;
            while ((value = iter.Next()) is not null)
            {
                index.Add(KeyValueComparer.ToKey(value), node, decl.BackwardsCompatible);
            }
        }
    }

    // ── Variable lookup ────────────────────────────────────────────────────

    /// <summary>
    /// Looks up the current value of a variable. Searches the local scope stack top-down
    /// first, then falls back to <see cref="Globals"/>. Returns <see cref="XdmSequence.Empty"/>
    /// when nothing is bound — the compiler would have caught undeclared references via
    /// XPST0008 in P3-04, so the empty fallback is only hit during bootstrap (initial globals).
    /// </summary>
    public XdmSequence LookupVariable(QName name)
    {
        for (int i = _variableStack.Count - 1; i >= _variableFloor; i--)
        {
            if (_variableStack[i].Key.Equals(name))
            {
                return _variableStack[i].Value;
            }
        }

        if (Globals.TryGetValue(name, out XdmSequence? value))
        {
            return value;
        }

        return XdmSequence.Empty;
    }
}

/// <summary>Composite key for the per-(document, name) key-index cache.</summary>
internal readonly struct KeyIndexKey : System.IEquatable<KeyIndexKey>
{
    /// <summary>Initializes the key.</summary>
    public KeyIndexKey(long treeId, QName name)
    {
        TreeId = treeId;
        Name = name;
    }

    /// <summary>Document identity.</summary>
    public long TreeId { get; }

    /// <summary>Key name.</summary>
    public QName Name { get; }

    /// <inheritdoc/>
    public bool Equals(KeyIndexKey other) => TreeId == other.TreeId && Name.Equals(other.Name);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is KeyIndexKey other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        unchecked
        {
            return (TreeId.GetHashCode() * 397) ^ Name.GetHashCode();
        }
    }
}

/// <summary>One frame on the template call stack.</summary>
internal readonly struct TemplateFrame
{
    /// <summary>Initializes a frame.</summary>
    public TemplateFrame(TemplateDecl template, SourceSpan callSite)
    {
        Template = template;
        CallSite = callSite;
    }

    /// <summary>The template whose body is executing.</summary>
    public TemplateDecl Template { get; }

    /// <summary>Source location of the <c>apply-templates</c> / <c>call-template</c> that invoked it.</summary>
    public SourceSpan CallSite { get; }
}

/// <summary>A variable an expression can see at a point of the run, for a debugger.</summary>
internal readonly struct VisibleVariable
{
    /// <summary>Initializes a variable.</summary>
    public VisibleVariable(QName name, XdmSequence value, bool isGlobal)
    {
        Name = name;
        Value = value;
        IsGlobal = isGlobal;
    }

    /// <summary>The variable name.</summary>
    public QName Name { get; }

    /// <summary>Its value.</summary>
    public XdmSequence Value { get; }

    /// <summary>True for a global variable or parameter, false for a local one.</summary>
    public bool IsGlobal { get; }
}
