using System;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace XTransform.Ide.Services;

/// <summary>Pretty-prints XML.</summary>
internal static class XmlFormatter
{
    /// <summary>Re-indents <paramref name="text"/> (two spaces), keeping its XML declaration, comments, processing instructions and DOCTYPE.</summary>
    /// <param name="text">Well-formed XML.</param>
    /// <returns>The indented text.</returns>
    /// <exception cref="XmlException">The text is not well-formed.</exception>
    public static string Format(string text)
    {
        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null, MaxCharactersFromEntities = 10_000_000 };
        XDocument document;
        using (StringReader input = new StringReader(text))
        using (XmlReader reader = XmlReader.Create(input, settings))
        {
            // Whitespace-only text between elements is dropped (LoadOptions.None), so the indentation below is the only whitespace there.
            document = XDocument.Load(reader, LoadOptions.None);
        }

        // XDocument.ToString() leaves out the declaration, so it is written from the original one.
        string body = document.ToString(SaveOptions.None);
        return document.Declaration is null ? body : document.Declaration + Environment.NewLine + body;
    }
}
