using System;
using System.Collections.Generic;

namespace XTransform;

/// <summary>Options for <see cref="XsltCompiler"/>.</summary>
public sealed class XsltCompilerOptions
{
    /// <summary>
    /// Resolves <c>xsl:include</c> / <c>xsl:import</c> targets and documents loaded at run
    /// time. Default: the local file system, no network access.
    /// </summary>
    public IResourceResolver? ResourceResolver { get; init; }

    /// <summary>
    /// .NET extension functions made available to the stylesheet. Each function is registered
    /// under its own <see cref="IExtensionFunction.Name"/> (which must be in a non-null
    /// namespace); the dictionary key is a free-form label.
    /// </summary>
    public IReadOnlyDictionary<string, IExtensionFunction>? ExtensionFunctions { get; init; }

    /// <summary>When true, any compile warning is reported as a static error.</summary>
    public bool TreatWarningsAsErrors { get; init; }

    /// <summary>
    /// When false, <c>document()</c> raises FOER0000 instead of loading a resource (the behaviour of
    /// <c>XsltSettings.EnableDocumentFunction = false</c> in the .NET framework). <c>doc()</c> and
    /// <c>xsl:include</c> / <c>xsl:import</c> are not affected. Default: true.
    /// </summary>
    public bool AllowDocumentFunction { get; init; } = true;

    /// <summary>
    /// When true, the external DTD subset and the external entities of a stylesheet module (for example the entity file
    /// that DocBook's stylesheets declare with <c>&lt;!ENTITY % common.entities SYSTEM "../common/entities.ent"&gt;</c>) are read,
    /// through <see cref="ResourceResolver"/> like <c>xsl:include</c>. A module read from an <see cref="System.Xml.XmlReader"/>
    /// uses that reader's own settings. Source documents never read external entities, whatever this says. Default: false.
    /// </summary>
    public bool AllowExternalEntities { get; init; }

    /// <summary>
    /// When true, the compiled stylesheet can be run under an <see cref="IXsltDebugger"/> (see <see cref="XsltTransformer.Debugger"/>): each
    /// instruction is wrapped in a step the debugger is asked about. Costs a little speed even without a debugger. Default: false.
    /// </summary>
    internal bool EnableDebugging { get; init; }

    /// <summary>Base URI for stylesheets supplied as a reader without their own base URI.</summary>
    public Uri? BaseUri { get; init; }
}
