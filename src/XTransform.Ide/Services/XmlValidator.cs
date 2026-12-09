using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Schema;

namespace XTransform.Ide.Services;

/// <summary>
/// The default <see cref="IXmlValidator"/>, built on <see cref="XmlSchemaSet"/>. Schemas are loaded from local files only: a remote
/// <c>xsi:schemaLocation</c> is reported as a warning instead of being fetched.
/// </summary>
internal sealed class XmlValidator : IXmlValidator
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const long MaxCharactersFromEntities = 10_000_000;

    /// <summary>The most diagnostics one validation reports, so a hopeless document cannot flood the list.</summary>
    internal const int MaxDiagnostics = 200;

    private static readonly XmlResolver s_localFilesOnly = new LocalFilesResolver();

    private readonly object _cacheLock = new object();
    private string? _cacheKey;
    private XmlSchemaSet? _cachedSet;
    private List<DocumentDiagnostic>? _cachedProblems;

    /// <inheritdoc />
    public ValidationOutcome Validate(string text, SchemaSource source, CancellationToken cancellationToken)
    {
        bool explicitSchemas = source.SchemaFiles.Count > 0;
        if (!explicitSchemas && !NamesItsSchema(text))
        {
            return new ValidationOutcome(false, string.Empty, Array.Empty<DocumentDiagnostic>());
        }

        string baseUri = source.DocumentPath is null ? string.Empty : new Uri(Path.GetFullPath(source.DocumentPath)).AbsoluteUri;
        List<DocumentDiagnostic> found = new List<DocumentDiagnostic>();
        XmlReaderSettings settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = s_localFilesOnly,
            MaxCharactersFromEntities = MaxCharactersFromEntities,
            ValidationType = ValidationType.Schema,
            ValidationFlags = XmlSchemaValidationFlags.ReportValidationWarnings | XmlSchemaValidationFlags.ProcessInlineSchema,
        };

        string name;
        if (explicitSchemas)
        {
            XmlSchemaSet set = LoadExplicit(source.SchemaFiles, found);
            settings.Schemas = set;
            name = string.Join(", ", source.SchemaFiles.Select(Path.GetFileName));
        }
        else
        {
            settings.ValidationFlags |= XmlSchemaValidationFlags.ProcessSchemaLocation;
            name = "the schema named in the document";
        }

        settings.ValidationEventHandler += (_, e) => Report(found, e, baseUri);

        try
        {
            using StringReader input = new StringReader(text);
            using XmlReader reader = XmlReader.Create(input, settings, baseUri);
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (found.Count >= MaxDiagnostics)
                {
                    break;
                }
            }
        }
        catch (XmlException ex)
        {
            found.Add(new DocumentDiagnostic(ex.Message, ex.LineNumber, ex.LinePosition));
        }

        return new ValidationOutcome(true, name, found);
    }

    // True when the root element carries xsi:schemaLocation or xsi:noNamespaceSchemaLocation, or the document has an inline schema.
    private static bool NamesItsSchema(string text)
    {
        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        try
        {
            using StringReader input = new StringReader(text);
            using XmlReader reader = XmlReader.Create(input, settings);
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                return reader.GetAttribute("schemaLocation", XsiNamespace) is not null
                    || reader.GetAttribute("noNamespaceSchemaLocation", XsiNamespace) is not null;
            }
        }
        catch (XmlException)
        {
            // Not well-formed: the well-formedness check reports it.
        }

        return false;
    }

    // Compiling a large schema is slow, so the last set is kept while the files and their write times are unchanged.
    private XmlSchemaSet LoadExplicit(IReadOnlyList<string> files, List<DocumentDiagnostic> problems)
    {
        string key = string.Join("|", files.Select(f => f + "@" + SafeStamp(f).ToString(CultureInfo.InvariantCulture)));
        lock (_cacheLock)
        {
            if (_cacheKey == key && _cachedSet is not null && _cachedProblems is not null)
            {
                problems.AddRange(_cachedProblems);
                return _cachedSet;
            }
        }

        List<DocumentDiagnostic> schemaProblems = new List<DocumentDiagnostic>();
        XmlSchemaSet set = new XmlSchemaSet { XmlResolver = s_localFilesOnly };
        string current = string.Empty;
        set.ValidationEventHandler += (_, e) => schemaProblems.Add(SchemaProblem(current, e));
        foreach (string file in files)
        {
            current = Path.GetFileName(file);
            try
            {
                using XmlReader reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = s_localFilesOnly });
                set.Add(null, reader);
            }
            catch (Exception ex) when (ex is XmlException or XmlSchemaException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                schemaProblems.Add(new DocumentDiagnostic(current + ": " + ex.Message, 0, 0));
            }
        }

        try
        {
            set.Compile();
        }
        catch (XmlSchemaException ex)
        {
            schemaProblems.Add(SchemaProblem(current, ex.Message, XmlSeverityType.Error));
        }

        lock (_cacheLock)
        {
            _cacheKey = key;
            _cachedSet = set;
            _cachedProblems = schemaProblems;
        }

        problems.AddRange(schemaProblems);
        return set;
    }

    private static long SafeStamp(string file)
    {
        try
        {
            return File.GetLastWriteTimeUtc(file).Ticks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static void Report(List<DocumentDiagnostic> found, ValidationEventArgs e, string documentUri)
    {
        if (found.Count >= MaxDiagnostics)
        {
            return;
        }

        // A problem inside a schema file that was loaded from an xsi hint has the schema's position, not the document's.
        string? sourceUri = e.Exception?.SourceUri;
        if (!string.IsNullOrEmpty(sourceUri) && !string.Equals(sourceUri, documentUri, StringComparison.OrdinalIgnoreCase))
        {
            found.Add(SchemaProblem(Path.GetFileName(new Uri(sourceUri).LocalPath), e));
            return;
        }

        DiagnosticSeverity severity = e.Severity == XmlSeverityType.Warning ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error;
        found.Add(new DocumentDiagnostic(
            e.Exception?.Message ?? e.Message,
            e.Exception?.LineNumber ?? 0,
            e.Exception?.LinePosition ?? 0,
            severity));
    }

    private static DocumentDiagnostic SchemaProblem(string file, ValidationEventArgs e) => SchemaProblem(file, e.Message, e.Severity);

    private static DocumentDiagnostic SchemaProblem(string file, string message, XmlSeverityType severity) => new DocumentDiagnostic(
        file + ": " + message,
        0,
        0,
        severity == XmlSeverityType.Warning ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error);

    // Reads local files and nothing else: a schema document cannot make the IDE fetch from the network.
    private sealed class LocalFilesResolver : XmlUrlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (!absoluteUri.IsFile)
            {
                throw new NotSupportedException("Only local files are loaded, not " + absoluteUri.GetLeftPart(UriPartial.Path));
            }

            return base.GetEntity(absoluteUri, role, ofObjectToReturn);
        }
    }
}
