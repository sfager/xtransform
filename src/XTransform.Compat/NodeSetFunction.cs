using System.Collections.Generic;
using XTransform.Xdm;

namespace XTransform.Compat;

/// <summary>
/// <c>msxsl:node-set()</c> and <c>exsl:node-set()</c>: in XSLT 2.0 a result tree fragment already is a node, so the function
/// returns its argument.
/// </summary>
internal sealed class NodeSetFunction : IExtensionFunction
{
    /// <summary>The namespace of <c>msxsl:node-set()</c>.</summary>
    public const string MsxslNamespace = "urn:schemas-microsoft-com:xslt";

    /// <summary>The namespace of <c>exsl:node-set()</c> (EXSLT).</summary>
    public const string ExslNamespace = "http://exslt.org/common";

    public NodeSetFunction(string namespaceUri)
    {
        Name = new QName(namespaceUri, "node-set");
    }

    public QName Name { get; }

    public IReadOnlyList<SequenceType> ArgumentTypes { get; } = new[] { SequenceType.AnySequence };

    public SequenceType ResultType => SequenceType.AnySequence;

    public XdmSequence Invoke(IReadOnlyList<XdmSequence> arguments) => arguments[0];
}
