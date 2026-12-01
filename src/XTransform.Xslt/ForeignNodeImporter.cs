// Nodes that an extension function builds itself belong to a tree with its own name pool. A run keeps every tree it uses in one pool
// (a node holds name codes, not names), so such a node must be copied into the run's pool before the stylesheet uses it.

using System.Collections.Generic;
using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>Copies element and document nodes that belong to another name pool into the pool of the current run.</summary>
internal static class ForeignNodeImporter
{
    /// <summary>The sequence with every element and document node of another pool replaced by a copy in <paramref name="pool"/>.</summary>
    public static XdmSequence Import(XdmSequence sequence, NamePool pool)
    {
        List<XdmItem>? items = null;
        for (int i = 0; i < sequence.Count; i++)
        {
            XdmItem item = sequence[i];
            if (item is XdmNode node && IsForeign(node, pool))
            {
                items ??= new List<XdmItem>(sequence);
                items[i] = Copy(node, pool);
            }
        }

        return items is null ? sequence : XdmSequence.From(items);
    }

    private static bool IsForeign(XdmNode node, NamePool pool) =>
        node.NodeKind is XdmNodeKind.Element or XdmNodeKind.Document && !ReferenceEquals(node.Handle.Tree.NamePool, pool);

    private static XdmNode Copy(XdmNode node, NamePool pool)
    {
        TreeBuilder builder = new TreeBuilder(pool, node.BaseUri);
        RemappingReceiver remap = new RemappingReceiver(builder, node.Handle.Tree.NamePool, pool);
        if (node.NodeKind == XdmNodeKind.Document)
        {
            TinyTreeEmitter.EmitSubtree(node.Handle.Tree, node.Handle.Index, remap);
            return builder.Build();
        }

        // An element is built inside a document node and taken out of it.
        builder.StartDocument();
        TinyTreeEmitter.EmitSubtree(node.Handle.Tree, node.Handle.Index, remap);
        builder.EndDocument();
        foreach (XdmNode child in builder.Build().Axis(Axis.Child))
        {
            return child;
        }

        return node;
    }

    private sealed class RemappingReceiver : IResultReceiver
    {
        private readonly IResultReceiver _target;
        private readonly NamePool _source;
        private readonly NamePool _destination;

        public RemappingReceiver(IResultReceiver target, NamePool source, NamePool destination)
        {
            _target = target;
            _source = source;
            _destination = destination;
        }

        private int Map(int nameCode) => nameCode < 0 ? nameCode : _destination.Allocate(_source.GetQName(nameCode));

        public void StartDocument() => _target.StartDocument();

        public void EndDocument() => _target.EndDocument();

        public void StartElement(int nameCode, SourceSpan location) => _target.StartElement(Map(nameCode), location);

        public void Namespace(string prefix, string uri) => _target.Namespace(prefix, uri);

        public void Attribute(int nameCode, string value, SourceSpan location) => _target.Attribute(Map(nameCode), value, location);

        public void EndElement() => _target.EndElement();

        public void Text(string text) => _target.Text(text);

        public void Comment(string text) => _target.Comment(text);

        public void ProcessingInstruction(string target, string data) => _target.ProcessingInstruction(target, data);

        public void Append(XdmItem item) => _target.Append(item);
    }
}
