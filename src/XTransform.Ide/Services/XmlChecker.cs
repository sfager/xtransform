using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Xml;

namespace XTransform.Ide.Services;

/// <summary>
/// The default <see cref="IXmlChecker"/>. It reads with the settings the engine itself uses for source documents: the DTD's internal
/// subset is parsed so declared entities work, nothing is fetched from outside the text, and entity expansion is capped.
/// </summary>
internal sealed class XmlChecker : IXmlChecker
{
    // The same cap as the engine's source-document reader (an entity expansion attack stops here).
    private const long MaxCharactersFromEntities = 10_000_000;

    /// <inheritdoc />
    public IReadOnlyList<DocumentDiagnostic> Check(string text, CancellationToken cancellationToken)
    {
        XmlReaderSettings settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = MaxCharactersFromEntities,
        };

        try
        {
            using StringReader input = new StringReader(text);
            using XmlReader reader = XmlReader.Create(input, settings);
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            return Array.Empty<DocumentDiagnostic>();
        }
        catch (XmlException ex)
        {
            // XmlException.Message ends with " Line n, position m."; the position is reported separately.
            return new[] { new DocumentDiagnostic(ex.Message, ex.LineNumber, ex.LinePosition) };
        }
    }
}
