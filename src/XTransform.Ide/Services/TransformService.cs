using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using XTransform.Xdm;

namespace XTransform.Ide.Services;

/// <summary>The default <see cref="ITransformService"/>, on the XTransform engine.</summary>
internal sealed class TransformService : ITransformService
{
    // The engine recurses deeply for recursive templates; the conformance harness uses the same stack size for its worker threads.
    private const int StackBytes = 256 * 1024 * 1024;

    // Result documents are captured in memory and never written, so this folder is never created.
    private static readonly Uri s_resultBase = new Uri("file:///xtransform-ide-results/");

    /// <inheritdoc />
    public Task<TransformResult> RunAsync(TransformRequest request, CancellationToken cancellationToken)
    {
        TaskCompletionSource<TransformResult> completion = new TaskCompletionSource<TransformResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread worker = new Thread(
            () =>
            {
                try
                {
                    completion.SetResult(Run(request, cancellationToken));
                }
                catch (Exception ex)
                {
                    // Run reports every expected failure in its result; anything else is a bug and surfaces to the caller.
                    completion.SetException(ex);
                }
            },
            StackBytes)
        {
            IsBackground = true,
            Name = "XTransform IDE transformation",
        };
        worker.Start();
        return completion.Task;
    }

    private static TransformResult Run(TransformRequest request, CancellationToken cancellationToken)
    {
        System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
        List<TransformDiagnostic> diagnostics = new List<TransformDiagnostic>();
        string? stylesheetModule = request.StylesheetPath;

        TransformResult Fail(bool cancelled) =>
            new TransformResult(false, cancelled, string.Empty, "xml", Array.Empty<ResultDocument>(), diagnostics, timer.Elapsed);

        XsltExecutable executable;
        try
        {
            XsltCompiler compiler = new XsltCompiler();
            using StringReader stylesheet = new StringReader(request.StylesheetText);
            executable = compiler.Compile(stylesheet, ToUri(request.StylesheetPath));
            foreach (Diagnostic warning in compiler.Warnings)
            {
                diagnostics.Add(FromEngine(TransformSeverity.Warning, warning, stylesheetModule));
            }
        }
        catch (XsltStaticException ex)
        {
            foreach (Diagnostic error in ex.Errors)
            {
                diagnostics.Add(FromEngine(TransformSeverity.Error, error, stylesheetModule));
            }

            return Fail(cancelled: false);
        }

        XsltTransformer transformer = executable.CreateTransformer();
        transformer.BaseOutputUri = s_resultBase;
        transformer.MessageListener = message => diagnostics.Add(new TransformDiagnostic(
            TransformSeverity.Message,
            string.Empty,
            message.Text,
            TransformOrigin.Stylesheet,
            ModuleOf(message.Location, stylesheetModule),
            message.Location.Line,
            message.Location.Column));
        CapturingResultDocuments resultDocuments = new CapturingResultDocuments();
        transformer.ResultDocumentHandler = resultDocuments;
        Profiler? profiler = request.Profile ? new Profiler() : null;
        transformer.TraceListener = profiler;

        StringWriter output = new StringWriter();
        try
        {
            using StringReader sourceText = new StringReader(request.SourceText);
            using XmlReader source = XmlReader.Create(sourceText, SourceSettings(), request.SourcePath);
            transformer.Transform(source, output, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Fail(cancelled: true);
        }
        catch (XmlException ex)
        {
            // The source (or a document it loads) is not well-formed; the position is in the source text.
            diagnostics.Add(new TransformDiagnostic(TransformSeverity.Error, string.Empty, ex.Message, TransformOrigin.Source, null, ex.LineNumber, ex.LinePosition));
            return Fail(cancelled: false);
        }
        catch (XTransformException ex)
        {
            diagnostics.Add(FromException(ex, stylesheetModule));
            return Fail(cancelled: false);
        }

        foreach (Diagnostic warning in transformer.Warnings)
        {
            diagnostics.Add(FromEngine(TransformSeverity.Warning, warning, stylesheetModule));
        }

        timer.Stop();
        return new TransformResult(
            true,
            false,
            output.ToString(),
            executable.OutputSettings.Method,
            resultDocuments.Documents,
            diagnostics,
            timer.Elapsed,
            profiler?.Report(module => ModuleOf(module, stylesheetModule)));
    }

    private static XmlReaderSettings SourceSettings() => new XmlReaderSettings
    {
        // The engine's own settings for source documents: the DTD's internal subset is parsed, nothing external is read, entity expansion is capped.
        DtdProcessing = DtdProcessing.Parse,
        XmlResolver = null,
        MaxCharactersFromEntities = 10_000_000,
    };

    private static Uri? ToUri(string? path) =>
        path is not null && Uri.TryCreate(path, UriKind.Absolute, out Uri? uri) ? uri : null;

    private static TransformDiagnostic FromEngine(TransformSeverity severity, Diagnostic diagnostic, string? stylesheetModule) =>
        new TransformDiagnostic(
            severity,
            diagnostic.Code.LocalName,
            diagnostic.Message,
            TransformOrigin.Stylesheet,
            ModuleOf(diagnostic.Location, stylesheetModule),
            diagnostic.Location.Line,
            diagnostic.Location.Column);

    private static TransformDiagnostic FromException(XTransformException ex, string? stylesheetModule) =>
        new TransformDiagnostic(
            TransformSeverity.Error,
            ex.ErrorCode.LocalName,
            ex.Message,
            TransformOrigin.Stylesheet,
            ModuleOf(ex.Location, stylesheetModule),
            ex.Location.Line,
            ex.Location.Column);

    // A position in the principal stylesheet text has no module of its own (or the module is the stylesheet's file); report those as null
    // so they point at the stylesheet being edited, and anything else as the module that was included or imported.
    private static string? ModuleOf(SourceSpan location, string? stylesheetModule) => ModuleOf(location.ModuleUri, stylesheetModule);

    private static string? ModuleOf(string? moduleUri, string? stylesheetModule)
    {
        if (moduleUri is null || SamePath(moduleUri, stylesheetModule))
        {
            return null;
        }

        return moduleUri;
    }

    private static bool SamePath(string moduleUri, string? path)
    {
        if (path is null)
        {
            return false;
        }

        string module = Uri.TryCreate(moduleUri, UriKind.Absolute, out Uri? uri) && uri.IsFile ? uri.LocalPath : moduleUri;
        return string.Equals(Path.GetFullPath(module), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
    }

    // xsl:result-document output is kept in memory, one stream per href.
    private sealed class CapturingResultDocuments : IResultDocumentHandler
    {
        private readonly List<ResultDocument> _documents = new List<ResultDocument>();

        public IReadOnlyList<ResultDocument> Documents => _documents;

        public Stream Open(Uri href) => new MemoryStream();

        public void Close(Uri href, Stream stream)
        {
            MemoryStream memory = (MemoryStream)stream;
            // StreamReader strips a byte-order mark and honours UTF-16/32 ones; without one the bytes are UTF-8.
            using StreamReader reader = new StreamReader(new MemoryStream(memory.ToArray()), System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            string title = s_resultBase.MakeRelativeUri(href).OriginalString;
            _documents.Add(new ResultDocument(Uri.UnescapeDataString(title), reader.ReadToEnd(), MethodFor(href)));
        }

        // The handler is not told the output method of a result document, so a file extension is the best guide.
        private static string MethodFor(Uri href)
        {
            string path = href.AbsolutePath;
            if (path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
            {
                return "html";
            }

            return path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? "text" : "xml";
        }
    }
}
