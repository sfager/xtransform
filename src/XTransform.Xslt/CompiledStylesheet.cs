using System.Collections.Generic;
using XTransform.Xdm;
using XTransform.Xslt.Instructions;

namespace XTransform.Xslt;

/// <summary>
/// The output of <see cref="StylesheetCompiler"/>, wrapped by the public
/// <c>XsltExecutable</c>; the type itself stays <c>internal</c>.
/// </summary>
internal sealed class CompiledStylesheet
{
    /// <summary>Initializes a compiled stylesheet.</summary>
    public CompiledStylesheet(
        StylesheetAssembly assembly,
        DeclarationTable declarations,
        IReadOnlyDictionary<QName, ModeTable> modes,
        IReadOnlyDictionary<TemplateDecl, CompiledTemplate> compiledTemplates,
        IReadOnlyDictionary<QName, IReadOnlyList<KeyDecl>> keys,
        XsltFunctionLibrary functions,
        PatternPredicateTable patternPredicates,
        IReadOnlyDictionary<GlobalVariableDecl, VariableValueBody> globalBodies,
        IReadOnlyList<Diagnostic> warnings,
        IReadOnlyDictionary<QName, XsltOutputSettings>? outputs = null,
        IReadOnlyDictionary<QName, IReadOnlyDictionary<int, string>>? characterMaps = null)
    {
        Assembly = assembly;
        Declarations = declarations;
        Modes = modes;
        CompiledTemplates = compiledTemplates;
        Keys = keys;
        Functions = functions;
        PatternPredicates = patternPredicates;
        GlobalBodies = globalBodies;
        Warnings = warnings;
        CharacterMaps = characterMaps ?? new Dictionary<QName, IReadOnlyDictionary<int, string>>();
        Outputs = outputs ?? new Dictionary<QName, XsltOutputSettings>
        {
            [OutputDeclarationCollector.Principal] = XsltOutputSettings.Default,
        };
    }

    /// <summary>
    /// Merged <c>xsl:output</c> definitions keyed by name; the unnamed (principal) definition
    /// is keyed by an empty <see cref="QName"/> and is always present.
    /// </summary>
    public IReadOnlyDictionary<QName, XsltOutputSettings> Outputs { get; }

    /// <summary>The character maps by name, each as a table from code point to replacement string.</summary>
    public IReadOnlyDictionary<QName, IReadOnlyDictionary<int, string>> CharacterMaps { get; }

    /// <summary>The principal (unnamed) output definition.</summary>
    public XsltOutputSettings PrincipalOutput => Outputs[OutputDeclarationCollector.Principal];

    /// <summary>The linked stylesheet assembly this was compiled from.</summary>
    public StylesheetAssembly Assembly { get; }

    /// <summary>The collected top-level declarations.</summary>
    public DeclarationTable Declarations { get; }

    /// <summary>Per-mode template-rule tables. Empty <see cref="QName"/> is the default mode.</summary>
    public IReadOnlyDictionary<QName, ModeTable> Modes { get; }

    /// <summary>Compiled template bodies keyed by their source <see cref="TemplateDecl"/>.</summary>
    public IReadOnlyDictionary<TemplateDecl, CompiledTemplate> CompiledTemplates { get; }

    /// <summary>Key declarations by expanded name; every xsl:key with the same name is in the list and they combine (XSLT 2.0 §16.3).</summary>
    public IReadOnlyDictionary<QName, IReadOnlyList<KeyDecl>> Keys { get; }

    /// <summary>The composite function library used at compile and run time.</summary>
    public XsltFunctionLibrary Functions { get; }

    /// <summary>Compiled predicates of the step patterns in this stylesheet (templates, keys, xsl:number).</summary>
    public PatternPredicateTable PatternPredicates { get; }

    /// <summary>Compiled content of global variables and parameters defined by a sequence constructor.</summary>
    public IReadOnlyDictionary<GlobalVariableDecl, VariableValueBody> GlobalBodies { get; }

    /// <summary>Non-fatal warnings produced during compilation.</summary>
    public IReadOnlyList<Diagnostic> Warnings { get; }
}
