using System;
using System.Runtime.CompilerServices;

namespace XTransform.Xdm;

/// <summary>
/// Lightweight handle to a single node within a <see cref="TinyTree"/>.
/// A value of this struct is only meaningful in conjunction with the tree it was obtained from.
/// The <c>_kindTag</c> discriminates between regular nodes (0), attribute nodes (1) and
/// namespace nodes (2) which live in separate index spaces inside the tree.
/// </summary>
internal readonly struct NodeHandle : IEquatable<NodeHandle>
{
    // 0 = regular node (kind from Tree.GetKind(Index))
    // 1 = attribute
    // 2 = namespace
    private readonly byte _kindTag;

    // For a namespace node: the element whose in-scope namespaces it belongs to. A declaration is shared by every descendant that inherits it,
    // but each inheriting element has its own namespace node (XDM §6.4), so identity needs the element as well as the declaration.
    private readonly int _namespaceOwner;

    private NodeHandle(TinyTree tree, int index, byte kindTag, int namespaceOwner = -1)
    {
        Tree = tree;
        Index = index;
        _kindTag = kindTag;
        _namespaceOwner = namespaceOwner;
    }

    // ── Factories ──────────────────────────────────────────────────────────────

    /// <summary>Creates a handle for a regular (node-array) node at <paramref name="index"/>.</summary>
    internal static NodeHandle ForNode(TinyTree tree, int index) => new NodeHandle(tree, index, 0);

    /// <summary>Creates a handle for the attribute at <paramref name="attrIndex"/> in the attribute array.</summary>
    internal static NodeHandle ForAttribute(TinyTree tree, int attrIndex) => new NodeHandle(tree, attrIndex, 1);

    /// <summary>Creates a handle for the namespace at <paramref name="nsIndex"/> in the namespace array, as a node of element <paramref name="ownerElement"/>.</summary>
    internal static NodeHandle ForNamespace(TinyTree tree, int nsIndex, int ownerElement) => new NodeHandle(tree, nsIndex, 2, ownerElement);

    /// <summary>
    /// Backward-compatible constructor that treats <paramref name="index"/> as a regular node index.
    /// Existing call sites that use <c>new NodeHandle(tree, index)</c> continue to compile.
    /// </summary>
    internal NodeHandle(TinyTree tree, int index) : this(tree, index, 0) { }

    // ── Core properties ────────────────────────────────────────────────────────

    /// <summary>The tree that owns this node.</summary>
    internal TinyTree Tree { get; }

    /// <summary>Zero-based index within the kind's own index space (node, attribute, or namespace).</summary>
    internal int Index { get; }

    /// <summary>True when this handle references an attribute node.</summary>
    internal bool IsAttribute => _kindTag == 1;

    /// <summary>True when this handle references a namespace node.</summary>
    internal bool IsNamespace => _kindTag == 2;

    /// <summary>True when this handle references a regular (node-array) node.</summary>
    internal bool IsRegularNode => _kindTag == 0;

    // ── Derived properties ─────────────────────────────────────────────────────

    /// <summary>
    /// Returns the XDM node kind for this handle.
    /// For regular nodes the kind is read from the tree; for attribute/namespace it is constant.
    /// </summary>
    internal XdmNodeKind NodeKind =>
        _kindTag switch
        {
            1 => XdmNodeKind.Attribute,
            2 => XdmNodeKind.Namespace,
            _ => Tree.GetKind(Index),
        };

    /// <summary>
    /// Returns the element node index that owns an attribute or namespace handle.
    /// For regular nodes returns the node's own index.
    /// Used by <see cref="XdmNode.CompareDocumentOrder"/>.
    /// </summary>
    internal int OwnerElementIndex =>
        _kindTag switch
        {
            1 => Tree.GetAttributeParent(Index),
            2 => _namespaceOwner,
            _ => Index,
        };

    // ── Equality ───────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public bool Equals(NodeHandle other) =>
        ReferenceEquals(Tree, other.Tree) && Index == other.Index && _kindTag == other._kindTag && _namespaceOwner == other._namespaceOwner;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NodeHandle h && Equals(h);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + (Tree is null ? 0 : RuntimeHelpers.GetHashCode(Tree));
            hash = hash * 31 + Index;
            hash = hash * 31 + _kindTag;
            hash = hash * 31 + _namespaceOwner;
            return hash;
        }
    }

    /// <summary>Equality operator.</summary>
    public static bool operator ==(NodeHandle l, NodeHandle r) => l.Equals(r);

    /// <summary>Inequality operator.</summary>
    public static bool operator !=(NodeHandle l, NodeHandle r) => !l.Equals(r);
}
