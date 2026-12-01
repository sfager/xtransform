using System;
using System.IO;
using System.Net;
using System.Xml;

namespace XTransform.Compat;

/// <summary>
/// The engine takes one resolver for a compiled stylesheet. .NET has two: one for <c>xsl:include</c> / <c>xsl:import</c> (given to
/// <c>Load</c>) and one for <c>document()</c> (given to <c>Transform</c>). This one acts as the first while the stylesheet is being
/// compiled and as the second after <see cref="EndCompilation"/>. With no document resolver, <c>document()</c> finds nothing, as
/// in the framework, which uses an <c>XmlNullResolver</c> there.
/// </summary>
internal sealed class RoleResolver : IResourceResolver
{
    private readonly XmlResolver? _stylesheetResolver;
    private readonly XmlResolver? _documentResolver;
    private bool _compiled;

    public RoleResolver(XmlResolver? stylesheetResolver, XmlResolver? documentResolver)
    {
        _stylesheetResolver = stylesheetResolver;
        _documentResolver = documentResolver;
    }

    /// <summary>From now on resources are opened for <c>document()</c>.</summary>
    public void EndCompilation() => _compiled = true;

    public Stream? Open(Uri uri)
    {
        XmlResolver? resolver = _compiled ? _documentResolver : _stylesheetResolver;

        // Without a resolver only local files can be read; the framework's default would also fetch from the network, which XTransform does not do.
        return resolver is null ? OpenFile(uri) : Open(resolver, uri);
    }

    private static FileStream? OpenFile(Uri uri) =>
        uri.IsFile && File.Exists(uri.LocalPath) ? File.OpenRead(uri.LocalPath) : null;

    private static Stream? Open(XmlResolver resolver, Uri uri)
    {
        try
        {
            return resolver.GetEntity(uri, null, typeof(Stream)) as Stream;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WebException or XmlException or UriFormatException or NotSupportedException)
        {
            // A resource that cannot be read is a resource that is not there; the engine raises the spec error.
            return null;
        }
    }
}
