using System;
using System.IO;
using System.Xml;

namespace XTransform.Service;

/// <summary>
/// Provides XSLT transformations using the XTransform XSLT 2.0 engine.
/// </summary>
public sealed class XTXsltService : IXsltService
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

        using StringReader stylesheetText = new StringReader(xslt);
        XsltExecutable executable = new XsltCompiler().Compile(stylesheetText);

        XmlReaderSettings readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };

        using StringReader inputText = new StringReader(xml);
        using XmlReader inputReader = XmlReader.Create(inputText, readerSettings);
        using StringWriter result = new StringWriter();
        executable.CreateTransformer().Transform(inputReader, result);
        return result.ToString();
    }
}
