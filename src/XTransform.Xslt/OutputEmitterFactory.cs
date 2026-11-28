// Picks the serializer for an xsl:output definition: method="xml" → XmlEmitter, method="text" → TextEmitter,
// method="html" → HtmlEmitter and method="xhtml" → XmlEmitter with the XHTML rules, the last two behind an HtmlOutputFilter.
// A character map in the definition puts a CharacterMapFilter in front of the emitter. Extension methods (a prefixed QName)
// are not supported.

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
                return WithCharacterMap(settings, pool, WithNormalization(settings, pool, XmlEmitter.Create(stream, pool, settings.ToXmlOptions())));
            case "text":
                return WithCharacterMap(settings, pool, WithNormalization(settings, pool, TextEmitter.Create(stream, settings.ToTextOptions())));
            case "html":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: false);
                return new HtmlOutputFilter(WithCharacterMap(settings, pool, WithNormalization(settings, pool, HtmlEmitter.Create(stream, pool, settings.ToHtmlOptions())), filter), pool, filter);
            }

            case "xhtml":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: true);
                return new HtmlOutputFilter(WithCharacterMap(settings, pool, WithNormalization(settings, pool, XmlEmitter.Create(stream, pool, settings.ToXmlOptions())), filter), pool, filter);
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
                return WithCharacterMap(settings, pool, WithNormalization(settings, pool, new XmlEmitter(writer, pool, settings.ToXmlOptions())));
            case "text":
                return WithCharacterMap(settings, pool, WithNormalization(settings, pool, new TextEmitter(new RawSpanWriter(writer, ownsInner: false))));
            case "html":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: false);
                return new HtmlOutputFilter(WithCharacterMap(settings, pool, WithNormalization(settings, pool, new HtmlEmitter(writer, pool, settings.ToHtmlOptions())), filter), pool, filter);
            }

            case "xhtml":
            {
                HtmlFilterOptions filter = settings.ToHtmlFilterOptions(xhtml: true);
                return new HtmlOutputFilter(WithCharacterMap(settings, pool, WithNormalization(settings, pool, new XmlEmitter(writer, pool, settings.ToXmlOptions())), filter), pool, filter);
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

    // Character maps are applied to what the emitter is given (XSLT 2.0 §20.1); the emitter is what the filter disposes.
    private static IResultReceiver WithCharacterMap(XsltOutputSettings settings, NamePool pool, IResultReceiver emitter, HtmlFilterOptions? html = null) =>
        settings.CharacterMap is { Count: > 0 } map
            ? new CharacterMapFilter(emitter, pool, map, settings.CdataSectionElements, html)
            : emitter;

    // The xml and text methods normalize in a filter; html and xhtml do it in HtmlOutputFilter. An unsupported form is SESU0011 for every method.
    private static IResultReceiver WithNormalization(XsltOutputSettings settings, NamePool pool, IResultReceiver next) =>
        settings.ParseNormalizationForm() is System.Text.NormalizationForm form ? new NormalizationFilter(next, pool, form) : next;

    private static NotSupportedException Unsupported(string method) =>
        new NotSupportedException($"Output method '{method}' is not supported (extension output methods are not implemented)");
}
