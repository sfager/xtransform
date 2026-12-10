// Compiles the body of an xsl:template / xsl:function / etc. to an XsltInstruction tree.
// P3-07 landed control-flow + output instructions; P3-08 threads the XsltCompileScope
// through compilation so XPath expressions see xsl:variable / xsl:param / global bindings.

// Compile methods intentionally return the abstract XsltInstruction (or null) so the
// per-node dispatch in CompileNode composes cleanly, even though individual methods
// construct one specific concrete type. Narrowing the return type would churn callers.
#pragma warning disable CA1859

using System;
using System.Collections.Generic;
using System.Linq;
using XTransform.Xdm;
using XTransform.Xslt.Instructions;
using XTransform.XPath;
using XTransform.XPath.ExpressionNodes;

namespace XTransform.Xslt;

/// <summary>Compiles XSLT instruction bodies.</summary>
internal static class InstructionCompiler
{
    /// <summary>
    /// Compiles one <see cref="TemplateDecl"/> into a <see cref="CompiledTemplate"/>, returning
    /// <see langword="null"/> when the template body references constructs that this phase of
    /// the compiler doesn't yet support (reported as diagnostics).
    /// </summary>
    /// <summary>Thread-local function library used for the current compilation.</summary>
    [System.ThreadStatic]
    private static FunctionLibrary? s_functions;

    [System.ThreadStatic]
    private static bool s_emitDebugSteps;

    /// <summary>True while compiling a stylesheet whose instructions are to be wrapped so a debugger can step through them.</summary>
    internal static bool EmitDebugSteps
    {
        get => s_emitDebugSteps;
        set => s_emitDebugSteps = value;
    }

    /// <summary>Thread-local table receiving the compiled predicates of patterns met while compiling.</summary>
    [System.ThreadStatic]
    private static PatternPredicateTable? s_patterns;

    /// <summary>The attribute sets of the stylesheet being compiled, for <c>use-attribute-sets</c>.</summary>
    [System.ThreadStatic]
    private static AttributeSetTable? s_attributeSets;

    /// <summary>
    /// Compiles the attribute sets (XSLT 2.0 §10.2): each set is the attributes of the sets it uses, then its own, for every
    /// declaration of the name in ascending import precedence. They see the global variables only.
    /// </summary>
    public static void CompileAttributeSets(
        DeclarationTable declarations,
        FunctionLibrary functions,
        PatternPredicateTable patterns,
        DiagnosticBag bag)
    {
        s_functions = functions;
        s_patterns = patterns;
        s_attributeSets = declarations.AttributeSets;
        try
        {
            foreach (AttributeSetSlot slot in declarations.AttributeSets.Slots)
            {
                List<XsltInstruction> parts = new List<XsltInstruction>();
                foreach (AttributeSetDecl decl in slot.Declarations)
                {
                    XsltInstruction? uses = UseAttributeSets(GetAttribute(decl.Element, "use-attribute-sets"), decl.Element);
                    if (uses is not null)
                    {
                        parts.Add(uses);
                    }

                    XsltCompileScope scope = XsltCompileScope.WithGlobals(declarations.GlobalVariables.Keys, declarations.NamespaceAliases);
                    parts.Add(CompileChildren(decl.Element, scope, bag));
                }

                slot.Body = new SequenceInstruction(parts, slot.Declarations[0].Element.Location);
            }
        }
        finally
        {
            s_functions = null;
            s_patterns = null;
            s_attributeSets = null;
        }
    }

    /// <summary>
    /// Compiles the <c>use</c> expression of an <c>xsl:key</c>, or its content when there is no <c>use</c>. The global variables are in scope
    /// (XSLT 2.0 §16.3), the local ones are not.
    /// </summary>
    public static void CompileKeyUse(KeyDecl key, DeclarationTable declarations, FunctionLibrary functions, PatternPredicateTable patterns, DiagnosticBag bag)
    {
        s_functions = functions;
        s_patterns = patterns;
        s_attributeSets = declarations.AttributeSets;
        try
        {
            XsltCompileScope scope = XsltCompileScope.WithGlobals(declarations.GlobalVariables.Keys, declarations.NamespaceAliases);
            if (key.UseExpression.Length > 0)
            {
                if (TryCompileXPath(key.UseExpression, key.Element, scope, bag, out BoundExpression? compiled))
                {
                    key.UseCompiled = compiled;
                }
            }
            else
            {
                key.UseBody = new VariableValueBody(CompileChildren(key.Element, scope, bag), buildsDocument: false);
            }
        }
        finally
        {
            s_functions = null;
            s_patterns = null;
            s_attributeSets = null;
        }
    }

    // The instruction that adds the attribute sets a use-attribute-sets value names; null when it names none.
    private static XsltInstruction? UseAttributeSets(string? names, StylesheetElement element)
    {
        if (string.IsNullOrWhiteSpace(names) || s_attributeSets is null)
        {
            return null;
        }

        List<AttributeSetSlot> sets = new List<AttributeSetSlot>();
        foreach (string token in names!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            // An unknown name or an unbound prefix is reported by AttributeSetReferenceValidator.
            if (LexicalQNameParser.TryResolve(token, element.InScopeNamespaces, out QName name, out _) && s_attributeSets.TryGet(name, out AttributeSetSlot slot))
            {
                sets.Add(slot);
            }
        }

        return sets.Count == 0 ? null : new UseAttributeSetsInstruction(sets.ToArray(), element.Location);
    }

    // Puts the attributes of the sets a use-attribute-sets value names in front of an element's content.
    private static XsltInstruction WithAttributeSets(string? names, StylesheetElement element, XsltInstruction body) =>
        UseAttributeSets(names, element) is { } uses ? new SequenceInstruction(new[] { uses, body }, element.Location) : body;

    public static CompiledTemplate? CompileTemplate(
        TemplateDecl decl,
        DeclarationTable declarations,
        FunctionLibrary functions,
        PatternPredicateTable patterns,
        DiagnosticBag bag)
    {
        s_functions = functions;
        s_patterns = patterns;
        s_attributeSets = declarations.AttributeSets;
        try
        {
            return CompileTemplateInner(decl, declarations, bag);
        }
        finally
        {
            s_functions = null;
            s_patterns = null;
            s_attributeSets = null;
        }
    }

    /// <summary>
    /// Compiles an <c>xsl:function</c> body into a <see cref="UserFunctionBody"/>. Params are
    /// pushed onto the variable scope stack at invocation time; the body's returned items are
    /// collected via <see cref="SequenceResultReceiver"/>.
    /// </summary>
    public static UserFunctionBody? CompileUserFunction(
        FunctionDecl decl,
        DeclarationTable declarations,
        FunctionLibrary functions,
        PatternPredicateTable patterns,
        DiagnosticBag bag)
    {
        s_functions = functions;
        s_patterns = patterns;
        s_attributeSets = declarations.AttributeSets;
        try
        {
            XsltCompileScope scope = XsltCompileScope.WithGlobals(declarations.GlobalVariables.Keys, declarations.NamespaceAliases);
            List<QName> paramNames = new List<QName>();
            List<SequenceType?> paramTypes = new List<SequenceType?>();
            int firstNonParam = 0;
            for (int i = 0; i < decl.Element.Children.Count; i++)
            {
                if (decl.Element.Children[i] is not StylesheetElement child)
                {
                    // Literal text starts the body: the params (if any) are behind us.
                    firstNonParam = i;
                    break;
                }

                if (!(child.IsXsltElement && string.Equals(child.Name.LocalName, "param", StringComparison.Ordinal)))
                {
                    firstNonParam = i;
                    break;
                }

                string? nameAttr = GetAttribute(child, "name");
                if (nameAttr is null)
                {
                    bag.Error(XsltErrors.XTSE0010, "xsl:param requires a name attribute", child.Location);
                    return null;
                }

                if (!LexicalQNameParser.TryResolve(nameAttr, child.InScopeNamespaces, out QName name, out string? why))
                {
                    bag.Error(XsltErrors.XTSE0010, $"Invalid param name '{nameAttr}': {why}", child.Location);
                    return null;
                }

                // XTSE0580: parameters have distinct names. XTSE0760: a function parameter has no default.
                if (paramNames.Contains(name))
                {
                    bag.Error(XsltErrors.XTSE0580, $"Two parameters of the function have the name '{name.ClarkName}'", child.Location);
                    return null;
                }

                if (!string.IsNullOrEmpty(GetAttribute(child, "select")) || child.Children.Count > 0)
                {
                    bag.Error(XsltErrors.XTSE0760, "An xsl:param of an xsl:function cannot have a default value", child.Location);
                    return null;
                }

                if (!SequenceTypes.TryParse(GetAttribute(child, "as"), child, bag, out SequenceType? paramType))
                {
                    return null;
                }

                paramTypes.Add(paramType);
                paramNames.Add(name);
                scope.Declare(name, SequenceType.AnySequence);
                firstNonParam = i + 1;
            }

            List<XsltInstruction> bodyInstructions = new List<XsltInstruction>();
            for (int i = firstNonParam; i < decl.Element.Children.Count; i++)
            {
                XsltInstruction? compiled = CompileNode(decl.Element.Children[i], scope, bag);
                if (compiled is not null)
                {
                    bodyInstructions.Add(compiled);
                }
            }

            XsltInstruction body = bodyInstructions.Count == 1
                ? bodyInstructions[0]
                : new SequenceInstruction(bodyInstructions, decl.Location);

            if (!SequenceTypes.TryParse(GetAttribute(decl.Element, "as"), decl.Element, bag, out SequenceType? resultType))
            {
                return null;
            }

            return new UserFunctionBody(paramNames, body, paramTypes, resultType, decl.Location, decl.Name);
        }
        finally
        {
            s_functions = null;
            s_patterns = null;
        }
    }

    private static CompiledTemplate? CompileTemplateInner(
        TemplateDecl decl,
        DeclarationTable declarations,
        DiagnosticBag bag)
    {
        XsltCompileScope scope = XsltCompileScope.WithGlobals(declarations.GlobalVariables.Keys, declarations.NamespaceAliases);

        // Pass 1: collect xsl:param children at the start of the template body. XSLT 2.0
        // §9.5 — params must precede every other sibling.
        List<ParamSlot> paramSlots = new List<ParamSlot>();
        int firstNonParam = 0;
        for (int i = 0; i < decl.Element.Children.Count; i++)
        {
            if (decl.Element.Children[i] is not StylesheetElement child)
            {
                // Literal text starts the body: the params (if any) are behind us.
                firstNonParam = i;
                break;
            }

            if (!(child.IsXsltElement && string.Equals(child.Name.LocalName, "param", StringComparison.Ordinal)))
            {
                firstNonParam = i;
                break;
            }

            if (!TryCompileParam(child, scope, bag, out ParamSlot? slot))
            {
                return null;
            }

            if (paramSlots.Exists(existing => existing.Name.Equals(slot!.Name)))
            {
                bag.Error(XsltErrors.XTSE0580, $"Two parameters of the template have the name '{slot!.Name.ClarkName}'", child.Location);
                return null;
            }

            paramSlots.Add(slot!);
            scope.Declare(slot!.Name, SequenceType.AnySequence);
            firstNonParam = i + 1;
        }

        // Pass 2: compile the remaining children as the body.
        List<XsltInstruction> bodyInstructions = new List<XsltInstruction>();
        for (int i = firstNonParam; i < decl.Element.Children.Count; i++)
        {
            XsltInstruction? compiled = CompileNode(decl.Element.Children[i], scope, bag);
            if (compiled is not null)
            {
                bodyInstructions.Add(compiled);
            }
        }

        XsltInstruction body = bodyInstructions.Count == 1
            ? bodyInstructions[0]
            : new SequenceInstruction(bodyInstructions, decl.Location);

        if (!SequenceTypes.TryParse(GetAttribute(decl.Element, "as"), decl.Element, bag, out SequenceType? resultType))
        {
            return null;
        }

        return new CompiledTemplate(decl, paramSlots, body, resultType);
    }

    private static XsltInstruction? CompileNode(
        StylesheetNode node,
        XsltCompileScope scope,
        DiagnosticBag bag)
    {
        // The variables in scope before the instruction runs: one it declares itself is not bound yet when a debugger stops before it.
        QName[]? before = s_emitDebugSteps && node is StylesheetElement ? scope.Names.ToArray() : null;
        XsltInstruction? compiled = CompileNodeCore(node, scope, bag);

        // Literal text is not a step; everything else is, when the stylesheet is compiled for debugging.
        if (before is not null && compiled is not null and not TextInstruction && s_functions is not null)
        {
            return new DebugStepInstruction(compiled, new DebugStaticContext((StylesheetElement)node, s_functions, before));
        }

        return compiled;
    }

    private static XsltInstruction? CompileNodeCore(
        StylesheetNode node,
        XsltCompileScope scope,
        DiagnosticBag bag)
    {
        if (node is StylesheetText text)
        {
            // Bare text nodes inside a template body (xml:space="preserve" or survivors of
            // whitespace stripping) become literal text instructions.
            return text.Text.Length == 0 ? null : new TextInstruction(text.Text, text.Location);
        }

        if (node is not StylesheetElement element)
        {
            return null;
        }

        // An extension instruction (an element in an extension namespace) and an XSLT element this version does not define are not
        // available here: their xsl:fallback runs instead (XSLT 2.0 §3.9, §18.2).
        if (element.IsUnknownXsltElement || (!element.IsXsltElement && IsExtensionElement(element)))
        {
            return CompileUnavailable(element, scope, bag);
        }

        if (!element.IsXsltElement)
        {
            return CompileLiteralResultElement(element, scope, bag);
        }

        return element.Name.LocalName switch
        {
            "if" => CompileIf(element, scope, bag),
            "choose" => CompileChoose(element, scope, bag),
            "for-each" => CompileForEach(element, scope, bag),
            "apply-templates" => CompileApplyTemplates(element, scope, bag),
            "call-template" => CompileCallTemplate(element, scope, bag),
            "value-of" => CompileValueOf(element, scope, bag),
            "text" => CompileText(element, bag),
            "variable" => CompileLocalVariable(element, scope, bag),
            "sequence" => CompileXslSequence(element, scope, bag),
            "copy" => CompileCopy(element, scope, bag),
            "copy-of" => CompileCopyOf(element, scope, bag),
            "element" => CompileXslElement(element, scope, bag),
            "attribute" => CompileXslAttribute(element, scope, bag),
            "namespace" => CompileXslNamespace(element, scope, bag),
            "comment" => CompileXslComment(element, scope, bag),
            "processing-instruction" => CompileXslPi(element, scope, bag),
            "document" => CompileXslDocument(element, scope, bag),
            "number" => CompileNumber(element, scope, bag),
            "analyze-string" => CompileAnalyzeString(element, scope, bag),
            "perform-sort" => CompilePerformSort(element, scope, bag),
            "for-each-group" => CompileForEachGroup(element, scope, bag),
            "next-match" => CompileNextRule(element, scope, bag, importsOnly: false),
            "apply-imports" => CompileNextRule(element, scope, bag, importsOnly: true),
            "message" => CompileMessage(element, scope, bag),
            "result-document" => CompileResultDocument(element, scope, bag),
            "fallback" => null,
            _ => null,
        };
    }

    private static bool IsExtensionElement(StylesheetElement element)
    {
        foreach (string uri in element.ExtensionNamespaceUris)
        {
            if (string.Equals(uri, element.Name.NamespaceUri, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static XsltInstruction CompileUnavailable(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        List<XsltInstruction> fallbacks = new List<XsltInstruction>();
        foreach (StylesheetNode child in element.Children)
        {
            if (child is StylesheetElement fallback && fallback.IsXsltElement && string.Equals(fallback.Name.LocalName, "fallback", StringComparison.Ordinal))
            {
                fallbacks.Add(CompileChildren(fallback, scope, bag));
            }
        }

        XsltInstruction? body = fallbacks.Count == 0
            ? null
            : fallbacks.Count == 1 ? fallbacks[0] : new SequenceInstruction(fallbacks, element.Location);
        string name = element.Name.NamespaceUri.Length == 0 ? element.Name.LocalName : "{" + element.Name.NamespaceUri + "}" + element.Name.LocalName;
        return new UnavailableInstruction(name, body, element.Location);
    }

    // ── xsl:message (XSLT 2.0 §17) and xsl:result-document (§19.1) ───────────────

    private static XsltInstruction? CompileMessage(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        BoundExpression? select = null;
        string? selectAttr = GetAttribute(element, "select");
        if (selectAttr is not null && !TryCompileXPath(selectAttr, element, scope, bag, out select))
        {
            return null;
        }

        CompiledAvt? terminate = CompileOptionalAvt(element, "terminate", scope, bag, out bool ok);
        if (!ok)
        {
            return null;
        }

        XsltInstruction? body = HasNonFallbackContent(element) ? CompileChildren(element, scope, bag) : null;
        return new MessageInstruction(select, body, terminate, element.InScopeNamespaces.BaseUri, element.Location);
    }

    private static readonly string[] s_resultDocumentSerialization =
    {
        "method", "encoding", "version", "indent", "omit-xml-declaration", "standalone",
        "doctype-public", "doctype-system", "byte-order-mark", "cdata-section-elements", "html-version", "include-content-type",
        "escape-uri-attributes", "media-type", "normalization-form", "use-character-maps", "undeclare-prefixes",
    };

    private static XsltInstruction? CompileResultDocument(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        CompiledAvt? href = CompileOptionalAvt(element, "href", scope, bag, out bool hrefOk);
        CompiledAvt? format = CompileOptionalAvt(element, "format", scope, bag, out bool formatOk);
        if (!hrefOk || !formatOk)
        {
            return null;
        }

        Dictionary<string, CompiledAvt> serialization = new Dictionary<string, CompiledAvt>(StringComparer.Ordinal);
        foreach (string name in s_resultDocumentSerialization)
        {
            CompiledAvt? avt = CompileOptionalAvt(element, name, scope, bag, out bool ok);
            if (!ok)
            {
                return null;
            }

            if (avt is not null)
            {
                serialization[name] = avt;
            }
        }

        return new ResultDocumentInstruction(href, format, serialization, CompileChildren(element, scope, bag), element.InScopeNamespaces, element.Location);
    }

    /// <summary>
    /// Compiles the content of every global variable and parameter that is defined by a sequence
    /// constructor (no <c>select</c>): XSLT 2.0 §9.3. Their scope is the global variables only.
    /// </summary>
    public static IReadOnlyDictionary<GlobalVariableDecl, VariableValueBody> CompileGlobalBodies(
        DeclarationTable declarations,
        FunctionLibrary functions,
        PatternPredicateTable patterns,
        DiagnosticBag bag)
    {
        Dictionary<GlobalVariableDecl, VariableValueBody> bodies = new Dictionary<GlobalVariableDecl, VariableValueBody>();
        s_functions = functions;
        s_patterns = patterns;
        s_attributeSets = declarations.AttributeSets;
        try
        {
            foreach (GlobalVariableDecl decl in declarations.GlobalVariables.Values)
            {
                if (!string.IsNullOrEmpty(decl.SelectExpression) || decl.Element.Children.Count == 0)
                {
                    continue;
                }

                XsltCompileScope scope = XsltCompileScope.WithGlobals(declarations.GlobalVariables.Keys, declarations.NamespaceAliases);
                bodies[decl] = new VariableValueBody(
                    CompileChildren(decl.Element, scope, bag),
                    buildsDocument: decl.AsType is null,
                    baseUri: decl.Element.InScopeNamespaces.BaseUri);
            }
        }
        finally
        {
            s_functions = null;
            s_patterns = null;
        }

        return bodies;
    }

    // ── xsl:analyze-string (XSLT 2.0 §15.1) ─────────────────────────────────────

    private static XsltInstruction? CompileAnalyzeString(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");
        string? regexAttr = GetAttribute(element, "regex");
        if (selectAttr is null || regexAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:analyze-string requires select and regex attributes", element.Location);
            return null;
        }

        // Content model: xsl:matching-substring?, xsl:non-matching-substring?, xsl:fallback* — in that order.
        StylesheetElement? matchingEl = null;
        StylesheetElement? nonMatchingEl = null;
        bool ok = true;
        foreach (StylesheetNode child in element.Children)
        {
            if (child is not StylesheetElement childEl || !childEl.IsXsltElement)
            {
                bag.Error(XsltErrors.XTSE0010, "xsl:analyze-string may contain only xsl:matching-substring, xsl:non-matching-substring and xsl:fallback", element.Location);
                ok = false;
                continue;
            }

            switch (childEl.Name.LocalName)
            {
                case "matching-substring":
                    if (matchingEl is not null || nonMatchingEl is not null)
                    {
                        bag.Error(XsltErrors.XTSE0010, "xsl:matching-substring must appear once, before xsl:non-matching-substring", childEl.Location);
                        ok = false;
                    }

                    matchingEl ??= childEl;
                    break;
                case "non-matching-substring":
                    if (nonMatchingEl is not null)
                    {
                        bag.Error(XsltErrors.XTSE0010, "xsl:non-matching-substring must appear at most once", childEl.Location);
                        ok = false;
                    }

                    nonMatchingEl ??= childEl;
                    break;
                case "fallback":
                    break;
                default:
                    bag.Error(XsltErrors.XTSE0010, $"xsl:{childEl.Name.LocalName} is not allowed inside xsl:analyze-string", childEl.Location);
                    ok = false;
                    break;
            }
        }

        if (matchingEl is null && nonMatchingEl is null && ok)
        {
            bag.Error(XsltErrors.XTSE1130, "xsl:analyze-string needs an xsl:matching-substring or an xsl:non-matching-substring", element.Location);
            ok = false;
        }

        if (!ok ||
            !TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
        {
            return null;
        }

        CompiledAvt? regex = CompileAvtString(regexAttr, element, scope, bag);
        CompiledAvt? flags = CompileOptionalAvt(element, "flags", scope, bag, out bool flagsOk);
        if (regex is null || !flagsOk)
        {
            return null;
        }

        // A regex written without expressions can be checked now (XTDE1140 / XTDE1145 as static errors).
        string? literalRegex = LiteralValue(regex);
        string? literalFlags = flags is null ? string.Empty : LiteralValue(flags);
        if (literalRegex is not null && literalFlags is not null)
        {
            try
            {
                AnalyzeStringInstruction.CompileRegex(literalRegex, literalFlags, element.Location);
            }
            catch (XsltDynamicException ex)
            {
                bag.Error(ex.ErrorCode, ex.Message, element.Location);
                return null;
            }
        }

        XsltInstruction? matching = matchingEl is null ? null : CompileChildren(matchingEl, scope, bag);
        XsltInstruction? nonMatching = nonMatchingEl is null ? null : CompileChildren(nonMatchingEl, scope, bag);
        return new AnalyzeStringInstruction(select!, regex, flags, matching, nonMatching, element.Location);
    }

    // The text of an AVT that contains no expressions, or null when it has any.
    private static string? LiteralValue(CompiledAvt avt)
    {
        if (avt.Parts.Count == 0)
        {
            return string.Empty;
        }

        return avt.Parts.Count == 1 && avt.Parts[0].Literal is string text ? text : null;
    }

    // ── xsl:number (XSLT 2.0 §12) ──────────────────────────────────────────────

    private static XsltInstruction? CompileNumber(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? valueAttr = GetAttribute(element, "value");
        string? selectAttr = GetAttribute(element, "select");
        string? levelAttr = GetAttribute(element, "level");
        string? countAttr = GetAttribute(element, "count");
        string? fromAttr = GetAttribute(element, "from");

        // XTSE0975: value is allowed only when select, level, count and from are all absent.
        if (valueAttr is not null && (selectAttr is not null || levelAttr is not null || countAttr is not null || fromAttr is not null))
        {
            bag.Error(
                XsltErrors.XTSE0975,
                "xsl:number: the value attribute cannot be combined with select, level, count or from",
                element.Location);
            return null;
        }

        NumberLevel level = NumberLevel.Single;
        if (levelAttr is not null)
        {
            switch (levelAttr.Trim())
            {
                case "single": level = NumberLevel.Single; break;
                case "multiple": level = NumberLevel.Multiple; break;
                case "any": level = NumberLevel.Any; break;
                default:
                    bag.Error(XsltErrors.XTSE0020, $"xsl:number: invalid level '{levelAttr}'", element.Location);
                    return null;
            }
        }

        BoundExpression? value = null;
        if (valueAttr is not null && !TryCompileXPath(valueAttr, element, scope, bag, out value, firstItemInCompat: true))
        {
            return null;
        }

        BoundExpression? select = null;
        if (selectAttr is not null && !TryCompileXPath(selectAttr, element, scope, bag, out select))
        {
            return null;
        }

        if (!TryParsePattern(countAttr, element, bag, out XTransform.XPath.Ast.PatternAst? count, scope) ||
            !TryParsePattern(fromAttr, element, bag, out XTransform.XPath.Ast.PatternAst? from, scope))
        {
            return null;
        }

        CompiledAvt? format = CompileOptionalAvt(element, "format", scope, bag, out bool ok1);
        CompiledAvt? lang = CompileOptionalAvt(element, "lang", scope, bag, out bool ok2);
        CompiledAvt? letterValue = CompileOptionalAvt(element, "letter-value", scope, bag, out bool ok3);
        CompiledAvt? ordinal = CompileOptionalAvt(element, "ordinal", scope, bag, out bool ok4);
        CompiledAvt? groupSep = CompileOptionalAvt(element, "grouping-separator", scope, bag, out bool ok5);
        CompiledAvt? groupSize = CompileOptionalAvt(element, "grouping-size", scope, bag, out bool ok6);
        if (!(ok1 && ok2 && ok3 && ok4 && ok5 && ok6))
        {
            return null;
        }

        return new NumberInstruction(
            value, select, level, count, from, format, lang, letterValue, ordinal, groupSep, groupSize, element.Location)
        {
            BackwardsCompatible = element.BackwardsCompatible,
        };
    }

    private static CompiledAvt? CompileOptionalAvt(
        StylesheetElement element, string name, XsltCompileScope scope, DiagnosticBag bag, out bool ok)
    {
        string? raw = GetAttribute(element, name);
        if (raw is null)
        {
            ok = true;
            return null;
        }

        CompiledAvt? avt = CompileAvtString(raw, element, scope, bag);
        ok = avt is not null;
        return avt;
    }

    private static bool TryParsePattern(
        string? text, StylesheetElement element, DiagnosticBag bag, out XTransform.XPath.Ast.PatternAst? pattern, XsltCompileScope? scope = null)
    {
        pattern = null;
        if (text is null)
        {
            return true;
        }

        // The current group and grouping key cannot be used in a pattern (XSLT 2.0 §14.1, §14.2).
        if (PatternCalls(text, "current-group"))
        {
            bag.Error(XsltErrors.XTSE1060, "current-group() cannot be used in a pattern", element.Location);
            return false;
        }

        if (PatternCalls(text, "current-grouping-key"))
        {
            bag.Error(XsltErrors.XTSE1070, "current-grouping-key() cannot be used in a pattern", element.Location);
            return false;
        }

        try
        {
            NamespaceBindingsResolver resolver = new NamespaceBindingsResolver(
                element.InScopeNamespaces,
                defaultElementNamespace: element.XPathDefaultNamespace,
                defaultFunctionNamespace: BuiltInFunctionLibrary.FnNamespace);
            pattern = XPathParser.ParsePattern(text, element.Location, resolver);
            s_patterns?.Register(pattern, resolver, s_functions ?? BuiltInFunctionLibrary.Instance, element.Location, bag, scope?.Names);
            return true;
        }
        catch (XTransformException ex)
        {
            bag.Error(ex.ErrorCode, ex.Message, element.Location);
            return false;
        }
    }

    // ── xsl:element / xsl:attribute / xsl:comment / xsl:processing-instruction / xsl:document ──

    private static XsltInstruction? CompileXslElement(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:element requires a name attribute", element.Location);
            return null;
        }

        CompiledAvt? nameAvt = CompileAvtString(nameAttr, element, scope, bag);
        if (nameAvt is null) { return null; }

        CompiledAvt? nsAvt = null;
        string? nsAttr = GetAttribute(element, "namespace");
        if (nsAttr is not null)
        {
            nsAvt = CompileAvtString(nsAttr, element, scope, bag);
            if (nsAvt is null) { return null; }
        }

        string defaultElementNs = element.InScopeNamespaces.Resolve(string.Empty) ?? string.Empty;
        XsltInstruction body = WithAttributeSets(GetAttribute(element, "use-attribute-sets"), element, CompileChildren(element, scope, bag));
        return new ElementInstruction(nameAvt, nsAvt, element.InScopeNamespaces, defaultElementNs, body, element.Location);
    }

    private static XsltInstruction? CompileXslAttribute(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:attribute requires a name attribute", element.Location);
            return null;
        }

        CompiledAvt? nameAvt = CompileAvtString(nameAttr, element, scope, bag);
        if (nameAvt is null) { return null; }

        CompiledAvt? nsAvt = null;
        string? nsAttr = GetAttribute(element, "namespace");
        if (nsAttr is not null)
        {
            nsAvt = CompileAvtString(nsAttr, element, scope, bag);
            if (nsAvt is null) { return null; }
        }

        string? selectExpr = GetAttribute(element, "select");
        BoundExpression? select = null;
        XsltInstruction? body = null;
        if (!string.IsNullOrEmpty(selectExpr))
        {
            if (!TryCompileXPath(selectExpr!, element, scope, bag, out select, firstItemInCompat: true))
            {
                return null;
            }
        }
        else
        {
            body = CompileChildren(element, scope, bag);
        }

        CompiledAvt? separatorAvt = null;
        if (GetAttribute(element, "separator") is string separatorAttr)
        {
            separatorAvt = CompileAvtString(separatorAttr, element, scope, bag);
            if (separatorAvt is null) { return null; }
        }

        return new AttributeInstruction(nameAvt, nsAvt, element.InScopeNamespaces, select, body, element.Location, separatorAvt);
    }

    // XSLT 2.0 §11.7: the value comes from exactly one of select and the content (XTSE0910).
    private static XsltInstruction? CompileXslNamespace(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:namespace requires a name attribute", element.Location);
            return null;
        }

        CompiledAvt? nameAvt = CompileAvtString(nameAttr, element, scope, bag);
        if (nameAvt is null)
        {
            return null;
        }

        string? selectExpr = GetAttribute(element, "select");
        bool hasContent = false;
        foreach (StylesheetNode child in element.Children)
        {
            if (child is StylesheetText || (child is StylesheetElement e && !(e.IsXsltElement && e.Name.LocalName == "fallback")))
            {
                hasContent = true;
            }
        }

        if ((selectExpr is not null) == hasContent)
        {
            bag.Error(XsltErrors.XTSE0910, "xsl:namespace must have either a select attribute or content, not both and not neither", element.Location);
            return null;
        }

        BoundExpression? select = null;
        XsltInstruction? body = null;
        if (selectExpr is not null)
        {
            if (!TryCompileXPath(selectExpr, element, scope, bag, out select, firstItemInCompat: true))
            {
                return null;
            }
        }
        else
        {
            body = CompileChildren(element, scope, bag);
        }

        return new NamespaceInstruction(nameAvt, select, body, element.Location);
    }
    private static XsltInstruction? CompileXslComment(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectExpr = GetAttribute(element, "select");
        BoundExpression? select = null;
        XsltInstruction? body = null;
        if (!string.IsNullOrEmpty(selectExpr))
        {
            if (!TryCompileXPath(selectExpr!, element, scope, bag, out select, firstItemInCompat: true))
            {
                return null;
            }
        }
        else
        {
            body = CompileChildren(element, scope, bag);
        }

        return new CommentInstruction(select, body, element.Location);
    }

    private static XsltInstruction? CompileXslPi(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:processing-instruction requires a name attribute", element.Location);
            return null;
        }

        CompiledAvt? nameAvt = CompileAvtString(nameAttr, element, scope, bag);
        if (nameAvt is null) { return null; }

        string? selectExpr = GetAttribute(element, "select");
        BoundExpression? select = null;
        XsltInstruction? body = null;
        if (!string.IsNullOrEmpty(selectExpr))
        {
            if (!TryCompileXPath(selectExpr!, element, scope, bag, out select, firstItemInCompat: true))
            {
                return null;
            }
        }
        else
        {
            body = CompileChildren(element, scope, bag);
        }

        return new ProcessingInstructionInstruction(nameAvt, select, body, element.Location);
    }

    private static XsltInstruction? CompileXslDocument(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        XsltInstruction body = CompileChildren(element, scope, bag);
        return new DocumentInstruction(body, element.Location);
    }

    /// <summary>Parses + compiles an AVT given its raw string value.</summary>
    private static CompiledAvt? CompileAvtString(string value, StylesheetElement scopeElement, XsltCompileScope scope, DiagnosticBag bag)
    {
        AttributeValueTemplate avt;
        try
        {
            avt = AttributeValueTemplate.Parse(value, scopeElement.Location);
        }
        catch (XsltStaticException ex)
        {
            foreach (Diagnostic d in ex.Errors)
            {
                bag.Add(d);
            }

            return null;
        }

        List<CompiledAvtPart> parts = new List<CompiledAvtPart>(avt.Parts.Count);
        foreach (AvtPart part in avt.Parts)
        {
            switch (part)
            {
                case AvtLiteral literal:
                    parts.Add(CompiledAvtPart.Literal_(literal.Text));
                    break;

                case AvtExpression expr:
                    if (!TryCompileXPath(expr.ExpressionText, scopeElement, scope, bag, out BoundExpression? compiled, firstItemInCompat: true))
                    {
                        return null;
                    }

                    parts.Add(CompiledAvtPart.Expression_(compiled!));
                    break;
            }
        }

        return new CompiledAvt(parts.ToArray());
    }

    // ── xsl:sequence / xsl:copy / xsl:copy-of ──────────────────────────────

    private static XsltInstruction? CompileXslSequence(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");
        if (selectAttr is not null && HasNonFallbackContent(element))
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:sequence has both a select attribute and content", element.Location);
            return null;
        }

        if (selectAttr is null)
        {
            // XSLT 2.0 §11.10: select is required; the body form is XSLT 3.0.
            bag.Error(XsltErrors.XTSE0010, "xsl:sequence requires a select attribute", element.Location);
            return null;
        }

        if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
        {
            return null;
        }

        return new XslSequenceInstruction(select!, element.Location);
    }

    // True when the element has children other than whitespace text and xsl:fallback.
    private static bool HasNonFallbackContent(StylesheetElement element)
    {
        for (int i = 0; i < element.Children.Count; i++)
        {
            StylesheetNode node = element.Children[i];
            if (node is StylesheetText text)
            {
                if (!text.IsWhitespaceOnly)
                {
                    return true;
                }

                continue;
            }

            if (node is StylesheetElement child &&
                !(child.IsXsltElement && string.Equals(child.Name.LocalName, "fallback", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private static XsltInstruction? CompileCopy(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        XsltInstruction body = CompileChildren(element, scope, bag);
        // copy-namespaces is yes or no (a value that is neither was reported by the attribute validator).
        string? copyNamespacesValue = GetAttribute(element, "copy-namespaces")?.Trim();
        bool copyNamespaces = !string.Equals(copyNamespacesValue, "no", StringComparison.Ordinal);
        return new CopyInstruction(body, element.Location, UseAttributeSets(GetAttribute(element, "use-attribute-sets"), element), copyNamespaces);
    }

    private static XsltInstruction? CompileCopyOf(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");
        if (selectAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:copy-of requires a select attribute", element.Location);
            return null;
        }

        if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
        {
            return null;
        }

        return new CopyOfInstruction(select!, element.Location);
    }

    // ── Content-producing instructions ─────────────────────────────────────

    private static XsltInstruction? CompileValueOf(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");

        // XSLT 2.0 §11.4: the value is the select expression or the sequence constructor, not both (XTSE0870).
        if (selectAttr is not null && element.Children.Count > 0)
        {
            bag.Error(XsltErrors.XTSE0870, "xsl:value-of has both a select attribute and content", element.Location);
            return null;
        }

        CompiledAvt? separator = CompileOptionalAvt(element, "separator", scope, bag, out bool separatorOk);
        if (!separatorOk)
        {
            return null;
        }

        // XSLT 2.0 §11.4: without a select attribute the instruction needs content (XTSE0870).
        if (selectAttr is null && element.Children.Count == 0)
        {
            bag.Error(XsltErrors.XTSE0870, "xsl:value-of has neither a select attribute nor content", element.Location);
            return null;
        }

        if (selectAttr is null)
        {
            VariableValueBody? body = element.Children.Count > 0
                ? new VariableValueBody(CompileChildren(element, scope, bag), buildsDocument: false)
                : null;
            return new ValueOfInstruction(null, separator, element.Location, body) { DisableOutputEscaping = ValueOfDisablesEscaping(element) };
        }

        if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select, firstItemInCompat: separator is null))
        {
            return null;
        }

        return new ValueOfInstruction(select!, separator, element.Location) { DisableOutputEscaping = ValueOfDisablesEscaping(element) };
    }

    private static bool ValueOfDisablesEscaping(StylesheetElement element)
    {
        return string.Equals(GetAttribute(element, "disable-output-escaping")?.Trim(), "yes", StringComparison.Ordinal);
    }

    private static XsltInstruction? CompileText(StylesheetElement element, DiagnosticBag bag)
    {
        string literal = ConcatTextChildren(element);

        // XSLT 2.0 §20.2 — the text is written as it is when the result is serialized.
        bool doe = string.Equals(GetAttribute(element, "disable-output-escaping")?.Trim(), "yes", StringComparison.Ordinal);

        return new TextInstruction(literal, element.Location, doe);
    }

    private static string ConcatTextChildren(StylesheetElement element)
    {
        if (element.Children.Count == 0)
        {
            return string.Empty;
        }

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < element.Children.Count; i++)
        {
            if (element.Children[i] is StylesheetText t)
            {
                sb.Append(t.Text);
            }
        }

        return sb.ToString();
    }

    // ── xsl:variable (local) ───────────────────────────────────────────────

    private static XsltInstruction? CompileLocalVariable(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:variable requires a name attribute", element.Location);
            return null;
        }

        if (!LexicalQNameParser.TryResolve(nameAttr, element.InScopeNamespaces, out QName name, out string? why))
        {
            bag.Error(XsltErrors.XTSE0010, $"Invalid variable name '{nameAttr}': {why}", element.Location);
            return null;
        }

        string? selectExpr = GetAttribute(element, "select");
        BoundExpression? select = null;
        if (!string.IsNullOrEmpty(selectExpr))
        {
            if (!TryCompileXPath(selectExpr!, element, scope, bag, out select))
            {
                return null;
            }
        }

        // XSLT 2.0 §9.3: without select the value is the content — a document node when there is no
        // as attribute, else the sequence the content constructs; an empty untyped variable is "".
        // The content is compiled before the variable is declared, so it cannot see itself.
        // XTSE0620: select and content together.
        if (!string.IsNullOrEmpty(selectExpr) && element.Children.Count > 0)
        {
            bag.Error(XsltErrors.XTSE0620, "xsl:variable has both a select attribute and content", element.Location);
            return null;
        }

        if (!SequenceTypes.TryParse(GetAttribute(element, "as"), element, bag, out SequenceType? asType))
        {
            return null;
        }

        VariableValueBody? body = null;
        if (select is null && string.IsNullOrEmpty(selectExpr))
        {
            bool hasAs = GetAttribute(element, "as") is not null;
            if (element.Children.Count > 0)
            {
                body = new VariableValueBody(CompileChildren(element, scope, bag), buildsDocument: !hasAs, baseUri: element.InScopeNamespaces.BaseUri);
            }
            else if (!hasAs && !TryCompileXPath("''", element, scope, bag, out select))
            {
                return null;
            }
        }

        // Add to scope so subsequent siblings see $name. Lexical extent is the enclosing
        // SequenceInstruction (restored by its finally block at runtime).
        scope.Declare(name, SequenceType.AnySequence);
        return new VariableInstruction(name, select, body, element.Location, asType);
    }

    // ── Literal result elements ────────────────────────────────────────────

    private static XsltInstruction? CompileLiteralResultElement(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        List<LiteralAttributeInstruction> attributes = new List<LiteralAttributeInstruction>();
        for (int i = 0; i < element.Attributes.Count; i++)
        {
            StylesheetAttribute attr = element.Attributes[i];
            if (string.Equals(attr.Name.NamespaceUri, XsltNamespace.Uri, StringComparison.Ordinal))
            {
                continue;
            }

            CompiledAvt? avt = CompileAvt(attr, element, scope, bag);
            if (avt is null)
            {
                continue;
            }

            attributes.Add(new LiteralAttributeInstruction(AliasedName(attr.Name, scope.NamespaceAliases, isAttribute: true), avt, attr.Location));
        }

        XsltInstruction body = CompileChildren(element, scope, bag);
        XsltInstruction? attributeSets = UseAttributeSets(GetAttribute(element, "use-attribute-sets", XsltNamespace.Uri), element);
        return new LiteralResultElementInstruction(AliasedName(element.Name, scope.NamespaceAliases), attributes, body, LiteralResultNamespaces(element, scope.NamespaceAliases), element.Location, attributeSets);
    }

    // XSLT 2.0 §11.1.2, §11.1.4: a literal result element gets a copy of the namespace nodes of the stylesheet element, except the XSLT
    // namespace and the namespaces that exclude-result-prefixes and extension-element-prefixes leave out; a namespace that
    // xsl:namespace-alias designates is replaced by its result namespace, with the result prefix.
    private static IReadOnlyList<NamespaceDeclaration> LiteralResultNamespaces(StylesheetElement element, NamespaceAliasTable aliases)
    {
        List<NamespaceDeclaration> declarations = new List<NamespaceDeclaration>();
        HashSet<string> prefixes = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> binding in element.InScopeNamespaces.AsDictionary())
        {
            if (binding.Key == "xml"
                || binding.Value.Length == 0
                || string.Equals(binding.Value, XsltNamespace.Uri, StringComparison.Ordinal)
                || System.Linq.Enumerable.Contains(element.ExcludedNamespaceUris, binding.Value))
            {
                continue;
            }

            string prefix = binding.Key;
            string uri = binding.Value;
            if (aliases.TryGetAlias(uri, out string resultUri, out string resultPrefix))
            {
                // An alias for the null namespace leaves no namespace node (a namespace node has a value).
                if (resultUri.Length == 0)
                {
                    continue;
                }

                prefix = resultPrefix;
                uri = resultUri;
            }

            if (prefixes.Add(prefix))
            {
                declarations.Add(new NamespaceDeclaration(prefix, uri));
            }
        }

        declarations.Sort((a, b) => string.CompareOrdinal(a.Prefix, b.Prefix));
        return declarations;
    }

    // The name a literal result element or attribute is given in the result: aliased when its namespace is (XSLT 2.0 §11.1.4).
    // An attribute in no namespace is never aliased; an element in no namespace is when stylesheet-prefix is #default and no default namespace is declared.
    private static QName AliasedName(QName name, NamespaceAliasTable aliases, bool isAttribute = false)
    {
        if ((!isAttribute || name.NamespaceUri.Length > 0) && aliases.TryGetAlias(name.NamespaceUri, out string resultUri, out string resultPrefix))
        {
            return new QName(resultPrefix, resultUri, name.LocalName);
        }

        return name;
    }
    private static CompiledAvt? CompileAvt(StylesheetAttribute attr, StylesheetElement scopeElement, XsltCompileScope scope, DiagnosticBag bag)
    {
        AttributeValueTemplate? avt = attr.ParsedTemplate ?? AttributeValueTemplate.Parse(attr.Value, attr.Location);
        List<CompiledAvtPart> parts = new List<CompiledAvtPart>(avt.Parts.Count);
        foreach (AvtPart part in avt.Parts)
        {
            switch (part)
            {
                case AvtLiteral literal:
                    parts.Add(CompiledAvtPart.Literal_(literal.Text));
                    break;

                case AvtExpression expr:
                    if (!TryCompileXPath(expr.ExpressionText, scopeElement, scope, bag, out BoundExpression? compiled, firstItemInCompat: true))
                    {
                        return null;
                    }

                    parts.Add(CompiledAvtPart.Expression_(compiled!));
                    break;
            }
        }

        return new CompiledAvt(parts.ToArray());
    }

    // ── Params ─────────────────────────────────────────────────────────────

    private static bool TryCompileParam(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag, out ParamSlot? slot)
    {
        slot = null;
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:param requires a name attribute", element.Location);
            return false;
        }

        if (!LexicalQNameParser.TryResolve(nameAttr, element.InScopeNamespaces, out QName name, out string? why))
        {
            bag.Error(XsltErrors.XTSE0010, $"Invalid param name '{nameAttr}': {why}", element.Location);
            return false;
        }

        bool required = string.Equals(GetAttribute(element, "required"), "yes", StringComparison.Ordinal);
        if (required && (!string.IsNullOrEmpty(GetAttribute(element, "select")) || element.Children.Count > 0))
        {
            // XSLT 2.0 §9.2: a required parameter has no default value.
            bag.Error(XsltErrors.XTSE0010, "xsl:param with required=\"yes\" must not have a select attribute or content", element.Location);
            return false;
        }

        string? selectExpr = GetAttribute(element, "select");
        if (!string.IsNullOrEmpty(selectExpr) && element.Children.Count > 0)
        {
            bag.Error(XsltErrors.XTSE0620, "xsl:param has both a select attribute and content", element.Location);
            return false;
        }

        if (!SequenceTypes.TryParse(GetAttribute(element, "as"), element, bag, out SequenceType? asType))
        {
            return false;
        }

        BoundExpression? defaultSelect = null;
        VariableValueBody? defaultBody = null;
        if (!string.IsNullOrEmpty(selectExpr))
        {
            if (!TryCompileXPath(selectExpr!, element, scope, bag, out defaultSelect))
            {
                return false;
            }
        }
        else if (element.Children.Count > 0)
        {
            // XSLT 2.0 §9.3: the content is a document node unless there is an as attribute.
            defaultBody = new VariableValueBody(CompileChildren(element, scope, bag), buildsDocument: asType is null, baseUri: element.InScopeNamespaces.BaseUri);
        }

        if (!TryParseTunnel(element, bag, out bool tunnelParam))
        {
            return false;
        }

        slot = new ParamSlot(name, defaultSelect, required, element.Location, defaultBody, asType, tunnelParam);
        return true;
    }

    // ── Control flow ───────────────────────────────────────────────────────

    private static XsltInstruction? CompileIf(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? testAttr = GetAttribute(element, "test");
        if (testAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:if requires a test attribute", element.Location);
            return null;
        }

        if (!TryCompileXPath(testAttr, element, scope, bag, out BoundExpression? test))
        {
            return null;
        }

        XsltInstruction body = CompileChildren(element, scope, bag);
        return new IfInstruction(test!, body, element.Location);
    }

    private static XsltInstruction? CompileChoose(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        List<ChooseBranch> whens = new List<ChooseBranch>();
        XsltInstruction? otherwise = null;

        for (int i = 0; i < element.Children.Count; i++)
        {
            if (element.Children[i] is not StylesheetElement child || !child.IsXsltElement)
            {
                continue;
            }

            switch (child.Name.LocalName)
            {
                case "when":
                    string? testAttr = GetAttribute(child, "test");
                    if (testAttr is null)
                    {
                        bag.Error(XsltErrors.XTSE0010, "xsl:when requires a test attribute", child.Location);
                        continue;
                    }

                    if (!TryCompileXPath(testAttr, child, scope, bag, out BoundExpression? test))
                    {
                        continue;
                    }

                    whens.Add(new ChooseBranch(test!, CompileChildren(child, scope, bag)));
                    break;

                case "otherwise":
                    otherwise = CompileChildren(child, scope, bag);
                    break;
            }
        }

        return new ChooseInstruction(whens, otherwise, element.Location);
    }

    private static XsltInstruction? CompileForEach(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");
        if (selectAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:for-each requires a select attribute", element.Location);
            return null;
        }

        if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
        {
            return null;
        }

        XsltInstruction body = CompileChildren(element, scope, bag);
        return new ForEachInstruction(select!, body, element.Location, CompileSortKeys(element, scope, bag));
    }

    // ── xsl:sort / xsl:perform-sort (XSLT 2.0 §13) ─────────────────────────────

    // The xsl:sort children of an instruction, in order.
    private static List<SortKey> CompileSortKeys(StylesheetElement parent, XsltCompileScope scope, DiagnosticBag bag)
    {
        List<SortKey> keys = new List<SortKey>();
        for (int i = 0; i < parent.Children.Count; i++)
        {
            if (parent.Children[i] is StylesheetElement child &&
                child.IsXsltElement &&
                string.Equals(child.Name.LocalName, "sort", StringComparison.Ordinal))
            {
                // XTSE1017: stable is only allowed on the first xsl:sort (XSLT 2.0 §13.1).
                if (keys.Count > 0 && GetAttribute(child, "stable") is not null)
                {
                    bag.Error(XsltErrors.XTSE1017, "The stable attribute is only allowed on the first xsl:sort", child.Location);
                }

                SortKey? key = CompileSortKey(child, scope, bag);
                if (key is not null)
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    private static SortKey? CompileSortKey(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");
        BoundExpression? select = null;
        VariableValueBody? content = null;
        if (selectAttr is not null)
        {
            if (element.Children.Count > 0)
            {
                bag.Error(XsltErrors.XTSE1015, "xsl:sort has both a select attribute and content", element.Location);
                return null;
            }

            if (!TryCompileXPath(selectAttr, element, scope, bag, out select, firstItemInCompat: true))
            {
                return null;
            }
        }
        else if (element.Children.Count > 0)
        {
            content = new VariableValueBody(CompileChildren(element, scope, bag), buildsDocument: false);
        }
        else if (!TryCompileXPath(".", element, scope, bag, out select))
        {
            return null;
        }

        CompiledAvt? order = CompileOptionalAvt(element, "order", scope, bag, out bool ok1);
        CompiledAvt? dataType = CompileOptionalAvt(element, "data-type", scope, bag, out bool ok2);
        CompiledAvt? caseOrder = CompileOptionalAvt(element, "case-order", scope, bag, out bool ok3);
        CompiledAvt? lang = CompileOptionalAvt(element, "lang", scope, bag, out bool ok4);
        CompiledAvt? collation = CompileOptionalAvt(element, "collation", scope, bag, out bool ok5);
        CompiledAvt? stable = CompileOptionalAvt(element, "stable", scope, bag, out bool ok6);
        if (!(ok1 && ok2 && ok3 && ok4 && ok5 && ok6))
        {
            return null;
        }

        // A literal value that is not allowed is a static error; one computed at run time is XTDE0030.
        if (!IsValidLiteral(order, "ascending", "descending") ||
            !IsValidLiteral(caseOrder, "upper-first", "lower-first") ||
            !IsValidLiteral(stable, "yes", "no") ||
            !IsValidDataType(dataType) ||
            !IsValidLanguageLiteral(lang))
        {
            bag.Error(XsltErrors.XTSE0020, "xsl:sort has an attribute with an invalid value", element.Location);
            return null;
        }

        return new SortKey(select, content, order, dataType, caseOrder, lang, collation, stable, element.Location) { DefaultCollation = element.DefaultCollationUri };
    }

    private static bool IsValidLiteral(CompiledAvt? avt, string a, string b)
    {
        string? text = avt is null ? null : LiteralValue(avt);
        if (text is null)
        {
            return true;
        }

        text = text.Trim();
        return string.Equals(text, a, StringComparison.Ordinal) || string.Equals(text, b, StringComparison.Ordinal);
    }

    // True when the pattern text calls the function <paramref name="name"/> (string literals are skipped).
    private static bool PatternCalls(string pattern, string name)
    {
        int i = 0;
        while (i < pattern.Length)
        {
            char c = pattern[i];
            if (c == '\'' || c == '"')
            {
                int close = pattern.IndexOf(c, i + 1);
                i = close < 0 ? pattern.Length : close + 1;
                continue;
            }

            if (string.CompareOrdinal(pattern, i, name, 0, name.Length) == 0 &&
                (i == 0 || !(char.IsLetterOrDigit(pattern[i - 1]) || pattern[i - 1] == '-' || pattern[i - 1] == '_' || pattern[i - 1] == '.' || pattern[i - 1] == ':')))
            {
                int j = i + name.Length;
                while (j < pattern.Length && char.IsWhiteSpace(pattern[j]))
                {
                    j++;
                }

                if (j < pattern.Length && pattern[j] == '(')
                {
                    return true;
                }
            }

            i++;
        }

        return false;
    }

    private static bool IsValidLanguageLiteral(CompiledAvt? avt)
    {
        string? text = avt is null ? null : LiteralValue(avt);
        return text is null || ItemSorter.IsValidLanguage(text.Trim());
    }

    private static bool IsValidDataType(CompiledAvt? avt)
    {
        string? text = avt is null ? null : LiteralValue(avt);
        if (text is null)
        {
            return true;
        }

        text = text.Trim();
        return text == "text" || text == "number" || text.IndexOf(':') > 0;
    }

    private static XsltInstruction? CompilePerformSort(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        List<SortKey> keys = CompileSortKeys(element, scope, bag);
        if (keys.Count == 0)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:perform-sort requires at least one xsl:sort", element.Location);
            return null;
        }

        string? selectAttr = GetAttribute(element, "select");
        if (selectAttr is not null)
        {
            if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
            {
                return null;
            }

            return new PerformSortInstruction(select, null, keys, element.Location);
        }

        // The content, other than the xsl:sort elements (which compile to nothing), builds the sequence.
        VariableValueBody content = new VariableValueBody(CompileChildren(element, scope, bag), buildsDocument: false);
        return new PerformSortInstruction(null, content, keys, element.Location);
    }

    // ── xsl:for-each-group (XSLT 2.0 §14) ──────────────────────────────────────

    private static XsltInstruction? CompileForEachGroup(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? selectAttr = GetAttribute(element, "select");
        if (selectAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:for-each-group requires a select attribute", element.Location);
            return null;
        }

        string? by = GetAttribute(element, "group-by");
        string? adjacent = GetAttribute(element, "group-adjacent");
        string? starting = GetAttribute(element, "group-starting-with");
        string? ending = GetAttribute(element, "group-ending-with");
        int given = (by is null ? 0 : 1) + (adjacent is null ? 0 : 1) + (starting is null ? 0 : 1) + (ending is null ? 0 : 1);
        if (given != 1)
        {
            bag.Error(
                XsltErrors.XTSE1080,
                "xsl:for-each-group must have exactly one of group-by, group-adjacent, group-starting-with and group-ending-with",
                element.Location);
            return null;
        }

        if (GetAttribute(element, "collation") is not null && by is null && adjacent is null)
        {
            bag.Error(
                XsltErrors.XTSE1090,
                "xsl:for-each-group: collation is only allowed with group-by or group-adjacent",
                element.Location);
            return null;
        }

        if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
        {
            return null;
        }

        GroupingMethod method = by is not null
            ? GroupingMethod.By
            : adjacent is not null
                ? GroupingMethod.Adjacent
                : starting is not null ? GroupingMethod.StartingWith : GroupingMethod.EndingWith;

        BoundExpression? key = null;
        XTransform.XPath.Ast.PatternAst? pattern = null;
        if (method is GroupingMethod.By or GroupingMethod.Adjacent)
        {
            if (!TryCompileXPath(by ?? adjacent!, element, scope, bag, out key))
            {
                return null;
            }
        }
        else if (!TryParsePattern(starting ?? ending, element, bag, out pattern, scope) || pattern is null)
        {
            return null;
        }

        CompiledAvt? collation = CompileOptionalAvt(element, "collation", scope, bag, out bool collationOk);
        if (!collationOk)
        {
            return null;
        }

        List<SortKey> sorts = CompileSortKeys(element, scope, bag);
        XsltInstruction body = CompileChildren(element, scope, bag);
        return new ForEachGroupInstruction(select!, method, key, pattern, collation, sorts, body, element.Location) { DefaultCollation = element.DefaultCollationUri };
    }

    // ── xsl:next-match / xsl:apply-imports (XSLT 2.0 §6.7) ──────────────────────

    private static XsltInstruction? CompileNextRule(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag, bool importsOnly)
    {
        string name = importsOnly ? "xsl:apply-imports" : "xsl:next-match";

        // The content is xsl:with-param (and xsl:fallback, which is ignored); anything else is an error.
        bool ok = true;
        for (int i = 0; i < element.Children.Count; i++)
        {
            StylesheetNode node = element.Children[i];
            if (node is StylesheetText text)
            {
                if (!text.IsWhitespaceOnly)
                {
                    bag.Error(XsltErrors.XTSE0010, $"{name} cannot contain text", element.Location);
                    ok = false;
                }

                continue;
            }

            if (node is StylesheetElement child &&
                !(child.IsXsltElement &&
                  (string.Equals(child.Name.LocalName, "with-param", StringComparison.Ordinal) ||
                   string.Equals(child.Name.LocalName, "fallback", StringComparison.Ordinal))))
            {
                bag.Error(XsltErrors.XTSE0010, $"{name} can only contain xsl:with-param and xsl:fallback", child.Location);
                ok = false;
            }
        }

        if (!ok)
        {
            return null;
        }

        List<WithParamInstruction> withParams = CollectWithParams(element, scope, bag);
        return new NextRuleInstruction(importsOnly, withParams, element.Location);
    }

    // ── apply-templates / call-template ────────────────────────────────────

    private static XsltInstruction? CompileApplyTemplates(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string selectAttr = GetAttribute(element, "select") ?? "child::node()";
        if (!TryCompileXPath(selectAttr, element, scope, bag, out BoundExpression? select))
        {
            return null;
        }

        string? modeAttr = GetAttribute(element, "mode");
        ApplyTemplatesMode modeSpec;
        QName mode = DeclarationCollector.DefaultMode;
        if (modeAttr is null || string.Equals(modeAttr, "#default", StringComparison.Ordinal))
        {
            modeSpec = ApplyTemplatesMode.Default;
        }
        else if (string.Equals(modeAttr, "#current", StringComparison.Ordinal))
        {
            modeSpec = ApplyTemplatesMode.Current;
        }
        else if (!LexicalQNameParser.TryResolve(modeAttr, element.InScopeNamespaces, out mode, out string? why))
        {
            bag.Error(XsltErrors.XTSE0010, $"Invalid mode '{modeAttr}' on xsl:apply-templates: {why}", element.Location);
            return null;
        }
        else
        {
            modeSpec = ApplyTemplatesMode.Named;
        }

        List<WithParamInstruction> withParams = CollectWithParams(element, scope, bag);
        return new ApplyTemplatesInstruction(select!, modeSpec, mode, withParams, element.Location, CompileSortKeys(element, scope, bag), GetAttribute(element, "select") is null);
    }

    private static XsltInstruction? CompileCallTemplate(StylesheetElement element, XsltCompileScope scope, DiagnosticBag bag)
    {
        string? nameAttr = GetAttribute(element, "name");
        if (nameAttr is null)
        {
            bag.Error(XsltErrors.XTSE0010, "xsl:call-template requires a name attribute", element.Location);
            return null;
        }

        if (!LexicalQNameParser.TryResolve(nameAttr, element.InScopeNamespaces, out QName name, out string? why))
        {
            bag.Error(XsltErrors.XTSE0010, $"Invalid template name '{nameAttr}': {why}", element.Location);
            return null;
        }

        List<WithParamInstruction> withParams = CollectWithParams(element, scope, bag);
        return new CallTemplateInstruction(name, withParams, element.Location);
    }

    private static List<WithParamInstruction> CollectWithParams(StylesheetElement parent, XsltCompileScope scope, DiagnosticBag bag)
    {
        List<WithParamInstruction> list = new List<WithParamInstruction>();
        for (int i = 0; i < parent.Children.Count; i++)
        {
            if (parent.Children[i] is not StylesheetElement child || !child.IsXsltElement)
            {
                continue;
            }

            if (!string.Equals(child.Name.LocalName, "with-param", StringComparison.Ordinal))
            {
                continue;
            }

            string? nameAttr = GetAttribute(child, "name");
            if (nameAttr is null)
            {
                bag.Error(XsltErrors.XTSE0010, "xsl:with-param requires a name attribute", child.Location);
                continue;
            }

            if (!LexicalQNameParser.TryResolve(nameAttr, child.InScopeNamespaces, out QName name, out string? why))
            {
                bag.Error(XsltErrors.XTSE0010, $"Invalid param name '{nameAttr}': {why}", child.Location);
                continue;
            }

            string? select = GetAttribute(child, "select");
            if (!string.IsNullOrEmpty(select) && child.Children.Count > 0)
            {
                bag.Error(XsltErrors.XTSE0620, "xsl:with-param has both a select attribute and content", child.Location);
                continue;
            }

            if (!SequenceTypes.TryParse(GetAttribute(child, "as"), child, bag, out SequenceType? asType))
            {
                continue;
            }

            BoundExpression? expr = null;
            VariableValueBody? body = null;
            if (!string.IsNullOrEmpty(select))
            {
                if (!TryCompileXPath(select!, child, scope, bag, out expr))
                {
                    continue;
                }
            }
            else if (child.Children.Count > 0)
            {
                // XSLT 2.0 §9.3: the content is a document node unless there is an as attribute.
                body = new VariableValueBody(CompileChildren(child, scope, bag), buildsDocument: asType is null, baseUri: child.InScopeNamespaces.BaseUri);
            }

            if (GetAttribute(child, "required") is not null)
            {
                bag.Error(XsltErrors.XTSE0090, "xsl:with-param does not allow a required attribute", child.Location);
                continue;
            }

            if (!TryParseTunnel(child, bag, out bool tunnelWithParam))
            {
                continue;
            }

            // XTSE0670: two with-params of one call name the same parameter (and both are, or neither is, tunnel).
            if (list.Exists(existing => existing.Name.Equals(name) && existing.IsTunnel == tunnelWithParam))
            {
                bag.Error(XsltErrors.XTSE0670, $"Two xsl:with-param elements of one call have the name '{name.ClarkName}'", child.Location);
                continue;
            }

            list.Add(new WithParamInstruction(name, expr, child.Location, body, asType, tunnelWithParam));
        }

        return list;
    }


    // tunnel="yes" | "no" (default no) on xsl:param and xsl:with-param; anything else is XTSE0020 (XSLT 2.0 §10.1.2).
    private static bool TryParseTunnel(StylesheetElement element, DiagnosticBag bag, out bool tunnel)
    {
        tunnel = false;
        string? value = GetAttribute(element, "tunnel");
        if (value is null)
        {
            return true;
        }

        value = value.Trim();
        if (value == "yes" || value == "true" || value == "1")
        {
            tunnel = true;
            return true;
        }

        if (value == "no" || value == "false" || value == "0")
        {
            return true;
        }

        bag.Error(XsltErrors.XTSE0020, $"The tunnel attribute must be yes or no, not '{value}'", element.Location);
        return false;
    }
    // ── Helpers ────────────────────────────────────────────────────────────

    private static XsltInstruction CompileChildren(StylesheetElement element, XsltCompileScope parentScope, DiagnosticBag bag)
    {
        // Nested bodies get their own scope so xsl:variable declarations don't leak upward.
        XsltCompileScope scope = parentScope.Enter();
        List<XsltInstruction> children = new List<XsltInstruction>();
        for (int i = 0; i < element.Children.Count; i++)
        {
            XsltInstruction? instr = CompileNode(element.Children[i], scope, bag);
            if (instr is not null)
            {
                children.Add(instr);
            }
        }

        return children.Count switch
        {
            0 => SequenceInstruction.Empty,
            1 => new SequenceInstruction(new XsltInstruction[] { children[0] }, element.Location),
            _ => new SequenceInstruction(children, element.Location),
        };
    }

    internal static bool TryCompileXPath(
        string expression,
        StylesheetElement scopeElement,
        XsltCompileScope scope,
        DiagnosticBag bag,
        out BoundExpression? compiled,
        bool firstItemInCompat = false)
    {
        try
        {
            NamespaceBindingsResolver resolver = new NamespaceBindingsResolver(
                scopeElement.InScopeNamespaces,
                defaultElementNamespace: scopeElement.XPathDefaultNamespace,
                defaultFunctionNamespace: BuiltInFunctionLibrary.FnNamespace);

            Dictionary<QName, SequenceType> externals = scope.AsExternalVariables();
            CompiledExpression ce = XPathCompiler.ParseAndCompile(
                expression, scopeElement.Location, resolver, s_functions ?? BuiltInFunctionLibrary.Instance, externals, scopeElement.BackwardsCompatible, scopeElement.DefaultCollationUri);
            // XSLT 2.0 §3.8: where one item is wanted, backwards-compatible code takes the first of a longer sequence.
            ExpressionNode root = firstItemInCompat && scopeElement.BackwardsCompatible
                ? new CompatConversionNode(CompatConversion.FirstItem, ce.Root)
                : ce.Root;
            compiled = new BoundExpression(root, ce.SlotCount, new List<QName>(scope.Names), ce.UsedExternalSlots);
            return true;
        }
        catch (XTransformException ex)
        {
            bag.Error(ex.ErrorCode, ex.Message, scopeElement.Location);
            compiled = null;
            return false;
        }
    }

    // The value of an attribute in a namespace (xsl:use-attribute-sets on a literal result element).
    private static string? GetAttribute(StylesheetElement element, string localName, string namespaceUri)
    {
        for (int i = 0; i < element.Attributes.Count; i++)
        {
            StylesheetAttribute attr = element.Attributes[i];
            if (string.Equals(attr.Name.NamespaceUri, namespaceUri, StringComparison.Ordinal) &&
                string.Equals(attr.Name.LocalName, localName, StringComparison.Ordinal))
            {
                return attr.Value;
            }
        }

        return null;
    }

    private static string? GetAttribute(StylesheetElement element, string localName)
    {
        for (int i = 0; i < element.Attributes.Count; i++)
        {
            StylesheetAttribute attr = element.Attributes[i];
            if (attr.Name.NamespaceUri.Length == 0 &&
                string.Equals(attr.Name.LocalName, localName, StringComparison.Ordinal))
            {
                return attr.Value;
            }
        }

        return null;
    }
}
