// XSLT 2.0 §11.9 — xsl:copy
//   Shallow copy of the context node; body produces the children/attributes.

using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Xslt.Instructions;

/// <summary>Compiled <c>xsl:copy</c>.</summary>
internal sealed class CopyInstruction : XsltInstruction
{
    /// <summary>Initializes an xsl:copy instruction.</summary>
    public CopyInstruction(XsltInstruction body, SourceSpan location, XsltInstruction? attributeSets = null, bool copyNamespaces = true)
        : base(location)
    {
        Body = body;
        AttributeSets = attributeSets;
        CopyNamespaces = copyNamespaces;
    }

    /// <summary>The attributes of the sets <c>use-attribute-sets</c> names; they are added only when an element is copied.</summary>
    public XsltInstruction? AttributeSets { get; }

    /// <summary>False when <c>copy-namespaces="no"</c>: a copied element gets only the namespaces its own name and attributes need.</summary>
    public bool CopyNamespaces { get; }

    /// <summary>Body producing the copied node's content (attributes + children).</summary>
    public XsltInstruction Body { get; }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        if (context.ContextItem is null)
        {
            throw new XsltDynamicException(XsltErrors.XTTE0945, "xsl:copy needs a context item", Location);
        }

        if (context.ContextItem is not XdmNode node)
        {
            // Atomic context item: xsl:copy emits the atomized value as text.
            if (context.ContextItem is XdmAtomicValue atomic)
            {
                receiver.Append(atomic);
            }

            return;
        }

        TinyTree tree = node.Handle.Tree;
        int index = node.Handle.Index;

        switch (node.NodeKind)
        {
            case XdmNodeKind.Element:
                receiver.StartElement(tree.GetNameCode(index), Location);
                if (receiver is IBaseUriReceiver baseReceiver && node.BaseUri is { } copiedBase)
                {
                    baseReceiver.BaseUri(copiedBase);
                }

                // XSLT 2.0 §11.9.1: the copy has the namespaces in scope on the original, unless copy-namespaces="no".
                if (CopyNamespaces)
                {
                    TinyTreeEmitter.EmitInScopeNamespaces(tree, index, receiver);
                }

                AttributeSets?.Execute(context, receiver, run);
                // Body produces the attributes + children. The caller is responsible for
                // ordering (xsl:attribute siblings before any content).
                Body.Execute(context, receiver, run);
                receiver.EndElement();
                return;

            case XdmNodeKind.Attribute:
                receiver.Attribute(tree.GetAttributeNameCode(index), tree.GetAttributeValue(index), Location);
                return;

            case XdmNodeKind.Text:
                receiver.Text(node.GetStringValue());
                return;

            case XdmNodeKind.Comment:
                receiver.Comment(node.GetStringValue());
                return;

            case XdmNodeKind.ProcessingInstruction:
                receiver.ProcessingInstruction(
                    node.NodeName!.Value.LocalName,
                    node.GetStringValue());
                return;

            case XdmNodeKind.Document:
                // A document node copies to a new document node with the content the body constructs (XSLT 2.0 §11.9).
                receiver.StartDocument();
                if (node.Handle.Tree.UnparsedEntities is { } entities && receiver is IUnparsedEntityReceiver entityReceiver)
                {
                    entityReceiver.UnparsedEntities(entities);
                }

                try
                {
                    // XSLT 2.0 §5.7.1 (XTDE0420): the content of a document node may not hold an attribute or namespace node.
                    XTransform.Serialization.SequenceNormalizer normalizer = new XTransform.Serialization.SequenceNormalizer(receiver, run.NamePool);
                    Body.Execute(context, normalizer, run);
                }
                finally
                {
                    receiver.EndDocument();
                }

                return;

            case XdmNodeKind.Namespace:
                receiver.Namespace(node.NodeName!.Value.LocalName, node.GetStringValue());
                return;
        }
    }
}
