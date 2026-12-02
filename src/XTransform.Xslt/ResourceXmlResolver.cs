using System;
using System.IO;
using System.Net;
using System.Xml;

namespace XTransform.Xslt;

/// <summary>
/// Lets the XML reader load the external DTD subset and external entities of a stylesheet module through the compiler's
/// <see cref="IResourceResolver"/>, the same way <c>xsl:include</c> and <c>xsl:import</c> are loaded. Used only when
/// <c>XsltCompilerOptions.AllowExternalEntities</c> is set, and never for source documents.
/// </summary>
internal sealed class ResourceXmlResolver : XmlResolver
{
    private readonly IResourceResolver _resolver;

    public ResourceXmlResolver(IResourceResolver resolver)
    {
        _resolver = resolver;
    }

    /// <inheritdoc/>
    public override ICredentials Credentials
    {
        set
        {
            // No credentials: the IResourceResolver decides what may be read.
        }
    }

    /// <inheritdoc/>
    public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
    {
        Stream? stream = _resolver.Open(absoluteUri);
        if (stream is null)
        {
            throw new FileNotFoundException("The resolver could not open the external entity.", absoluteUri.OriginalString);
        }

        return stream;
    }
}
