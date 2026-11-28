// Picks the serializer for an xsl:output definition: method="xml" → XmlEmitter, method="text" → TextEmitter,
// method="html" → HtmlEmitter and method="xhtml" → XmlEmitter with the XHTML rules, both behind an HtmlOutputFilter.
// Extension methods (a prefixed QName) are not supported.

using System;
using System.IO;
using XTransform.Serialization;
using XTransform.Xdm;

namespace XTransform.Xslt;

/// <summary>Creates the emitter selected by <see cref="XsltOutputSettings.Method"/>.</summary>
internal static class OutputEmitterFactory
{
    /// <summary>Creates an emitter that encodes to <paramref name="stream"/> (the stream stays open).</summary>
    public static IResultReceiver Create(XsltOutputSettings settings, Stream stream, NamePool pool)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }
#pragma warning restore CA1510

        switch (settings.Method)
        {
            case "xml":
                return XmlEmitter.Create(stream, pool, settings.ToXmlOptions());
            case "text":
                return TextEmitter.Create(stream, settings.ToTextOptions());
            case "html":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: false);
                return new HtmlOutputFilter(HtmlEmitter.Create(stream, pool, settings.ToHtmlOptions()), pool, filter);
            }

            case "xhtml":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: true);
                return new HtmlOutputFilter(XmlEmitter.Create(stream, pool, settings.ToXmlOptions()), pool, filter);
            }

            default:
                throw Unsupported(settings.Method);
        }
    }

    /// <summary>Creates an emitter over <paramref name="writer"/>; the caller owns the writer's encoding.</summary>
    public static IResultReceiver Create(XsltOutputSettings settings, TextWriter writer, NamePool pool)
    {
#pragma warning disable CA1510 // ArgumentNullException.ThrowIfNull not available on netstandard2.0
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }
#pragma warning restore CA1510

        switch (settings.Method)
        {
            case "xml":
                return new XmlEmitter(writer, pool, settings.ToXmlOptions());
            case "text":
                return new TextEmitter(writer);
            case "html":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: false);
                return new HtmlOutputFilter(new HtmlEmitter(writer, pool, settings.ToHtmlOptions()), pool, filter);
            }

            case "xhtml":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: true);
                return new HtmlOutputFilter(new XmlEmitter(writer, pool, settings.ToXmlOptions()), pool, filter);
            }

            default:
                throw Unsupported(settings.Method);
        }
    }

    /// <summary>
    /// Creates a receiver that feeds a caller-supplied <see cref="System.Xml.XmlWriter"/>. The
    /// writer's own settings (indentation, declaration, conformance level) apply; the
    /// stylesheet's <c>xsl:output</c> parameters do not.
    /// </summary>
    public static IResultReceiver CreateForXmlWriter(System.Xml.XmlWriter writer, NamePool pool) =>
        new XmlWriterReceiver(writer, pool);

    private static NotSupportedException Unsupported(string method) =>
        new NotSupportedException($"Output method '{method}' is not supported (extension output methods are not implemented)");
}
