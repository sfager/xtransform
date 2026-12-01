using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Xsl;

namespace XTransform.Service;

/// <summary>
/// Provides XSLT transformations using the .NET <see cref="XslCompiledTransform"/> processor.
/// </summary>
public sealed class MSXsltService : IXsltService
{
    /// <inheritdoc />
    public string Transform(string xml, string xslt)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentNullException.ThrowIfNull(xslt);
#else
        if (xml == null)
        {
            throw new ArgumentNullException(nameof(xml));
        }

        if (xslt == null)
        {
            throw new ArgumentNullException(nameof(xslt));
        }
#endif

        XmlReaderSettings readerSettings = CreateReaderSettings();
        XslCompiledTransform transform = new XslCompiledTransform();

        using StringReader stylesheetText = new StringReader(xslt);
        using XmlReader stylesheetReader = XmlReader.Create(stylesheetText, readerSettings);
        transform.Load(stylesheetReader, XsltSettings.Default, null);

        using StringReader inputText = new StringReader(xml);
        using XmlReader inputReader = XmlReader.Create(inputText, readerSettings);
        StringBuilder result = new StringBuilder();
        using XmlWriter outputWriter = XmlWriter.Create(result, transform.OutputSettings);
        transform.Transform(inputReader, outputWriter);
        outputWriter.Flush();

        return result.ToString();
    }

    private static XmlReaderSettings CreateReaderSettings()
    {
        return new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
    }
}
