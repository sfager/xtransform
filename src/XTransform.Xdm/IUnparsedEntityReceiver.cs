using System.Collections.Generic;

namespace XTransform.Xdm;

/// <summary>
/// A receiver that builds a document and can take over the unparsed entities of the document it is copied from, so that
/// <c>unparsed-entity-uri()</c> still answers on the copy (XSLT 2.0 §16.6.4, §11.9.1, §11.9.2).
/// </summary>
internal interface IUnparsedEntityReceiver
{
    /// <summary>Records the unparsed entities of the document being copied.</summary>
    public void UnparsedEntities(IReadOnlyDictionary<string, UnparsedEntity> entities);
}
