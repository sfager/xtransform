// Runs one xslt30-test case through XsltCompiler + XsltTransformer and checks the result.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using XTransform.XPath;
using XTransform.XPath.Operators;
using XTransform.Xdm;

namespace XTransform.Conformance;

internal enum XsltOutcome
{
    Pass,
    Fail,
    Skip,
}

/// <summary>Which pipeline stage a failure came from.</summary>
internal enum XsltFailureStage
{
    None,
    Compile,
    Run,
    Compare,
}

internal sealed record XsltTestResult(XsltOutcome Outcome, XsltFailureStage Stage, string? Detail);

internal static class XsltTestRunner
{
    // Per-test limit; XTRANSFORM_XSLT_TIMEOUT_SECONDS overrides it. The 54 MB unicode-90 inputs need
    // headroom: several tests take 8 to 12 seconds on a loaded machine.
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(
        int.TryParse(Environment.GetEnvironmentVariable("XTRANSFORM_XSLT_TIMEOUT_SECONDS"), out int seconds) && seconds > 0 ? seconds : 20);

    private static readonly Dictionary<string, string> s_defaultPrefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["xs"] = "http://www.w3.org/2001/XMLSchema",
        ["fn"] = "http://www.w3.org/2005/xpath-functions",
        ["xsl"] = "http://www.w3.org/1999/XSL/Transform",
        ["err"] = "http://www.w3.org/2005/xqt-errors",
        ["math"] = "http://www.w3.org/2005/xpath-functions/math",
    };

    /// <summary>Runs one case under a watchdog: compile, run and comparison all count towards the limit.</summary>
    public static XsltTestResult Run(XsltTestCase tc, XsltTestSet set)
    {
        XsltTestResult? result = null;
        Exception? crash = null;
        Thread worker = new Thread(
            () =>
            {
                try
                {
                    result = RunUnguarded(tc, set);
                }
                catch (Exception ex)
                {
                    crash = ex;
                }
            },
            256 * 1024 * 1024)
        {
            IsBackground = true,
        };
        worker.Start();
        if (!worker.Join(s_timeout + TimeSpan.FromSeconds(20)))
        {
            return new XsltTestResult(XsltOutcome.Fail, XsltFailureStage.Run, "hang: compile, run or comparison did not finish");
        }

        if (crash is not null)
        {
            return new XsltTestResult(XsltOutcome.Fail, XsltFailureStage.Run, "harness exception: " + crash.GetType().Name + ": " + crash.Message);
        }

        return result!;
    }

    private static XsltTestResult RunUnguarded(XsltTestCase tc, XsltTestSet set)
    {
        if (tc.UsesPackages)
        {
            return Skip("packages are XSLT 3.0");
        }

        XsltTestEnvironment? env = tc.InlineEnvironment;
        if (tc.EnvironmentRef is not null && !set.Environments.TryGetValue(tc.EnvironmentRef, out env))
        {
            return Skip($"unknown environment '{tc.EnvironmentRef}'");
        }

        // The principal stylesheet comes from the test, or else from its environment.
        string? stylesheetFile = tc.StylesheetFile ?? env?.StylesheetFile;
        // A source document can hold the stylesheet (an xml-stylesheet processing instruction naming an element of the document by its ID).
        string? embedded = stylesheetFile is null ? EmbeddedStylesheetUri(env) : null;
        stylesheetFile ??= embedded;
        if (stylesheetFile is null || tc.Result is null)
        {
            return Skip("no principal stylesheet file or result");
        }

        List<XsltTestParam> allParams = new List<XsltTestParam>();
        if (env is not null)
        {
            allParams.AddRange(env.Params);
        }

        allParams.AddRange(tc.Params);
        if (allParams.Any(p => p.IsStatic))
        {
            return Skip("static parameters are not supported by the harness");
        }

        // ── Compile ──────────────────────────────────────────────────────────
        XsltExecutable? exe = null;
        List<string> errorCodes = new List<string>();
        string? errorDetail = null;
        bool isErrorStage = false;
        try
        {
            exe = new XsltCompiler().Compile(new Uri(stylesheetFile));
        }
        catch (Exception ex)
        {
            Capture(ex, errorCodes, out errorDetail);
            isErrorStage = true;
            if (ex is NotSupportedException)
            {
                return Skip(errorDetail);
            }
        }

        // ── Run ──────────────────────────────────────────────────────────────
        string? output = null;
        XsltRunCapture capture = new XsltRunCapture();
        if (exe is not null)
        {
            try
            {
                output = Execute(exe, tc, env, allParams, capture, set);
            }
            catch (SkipException sk)
            {
                return Skip(sk.Message);
            }
            catch (NotSupportedException ex)
            {
                return Skip(ex.Message);
            }
            catch (Exception ex)
            {
                Capture(ex, errorCodes, out errorDetail);
            }
        }

        XsltFailureStage failStage = exe is null ? XsltFailureStage.Compile : XsltFailureStage.Run;
        _ = isErrorStage;

        // ── Compare ──────────────────────────────────────────────────────────
        XsltActual actual = new XsltActual(output, errorCodes, errorDetail, set.Directory) { Capture = capture };

        // XTRANSFORM_XSLT_DUMP=<dir> writes each case's serialized output for inspection.
        string? dumpDir = Environment.GetEnvironmentVariable("XTRANSFORM_XSLT_DUMP");
        if (!string.IsNullOrEmpty(dumpDir))
        {
            Directory.CreateDirectory(dumpDir!);
            File.WriteAllText(
                Path.Combine(dumpDir!, set.Name + "__" + tc.Name + ".txt"),
                output ?? ("ERROR " + errorDetail));
        }
        (bool passed, string? detail) = XsltResultComparer.Check(tc.Result.Elements().FirstOrDefault(), actual);
        if (passed)
        {
            return new XsltTestResult(XsltOutcome.Pass, XsltFailureStage.None, null);
        }

        XsltFailureStage stage = actual.ErrorCodes.Count > 0 ? failStage : XsltFailureStage.Compare;
        if (detail is not null && detail.StartsWith("unsupported:", StringComparison.Ordinal))
        {
            return Skip(detail);
        }

        return new XsltTestResult(XsltOutcome.Fail, stage, detail);
    }

    // The URI of the stylesheet module an embedded-stylesheet test names: the href of the xml-stylesheet processing instruction of its
    // source document, resolved against the document (XSLT 2.0 §3.7).
    private static string? EmbeddedStylesheetUri(XsltTestEnvironment? env)
    {
        XsltTestSource? source = env?.Sources.FirstOrDefault(s => s.DefinesStylesheet && s.File is not null);
        if (source is null)
        {
            return null;
        }

        string text = File.ReadAllText(source.File!);
        Match pi = Regex.Match(text, @"<\?xml-stylesheet\s[^>]*?href\s*=\s*['""]([^'""]*)['""]");
        if (!pi.Success)
        {
            return null;
        }

        string href = pi.Groups[1].Value;
        return href.Length > 0 && href[0] == (char)35 ? new Uri(source.File!).AbsoluteUri + href : new Uri(new Uri(source.File!), href).AbsoluteUri;
    }

    private static XsltTestResult Skip(string? why) => new XsltTestResult(XsltOutcome.Skip, XsltFailureStage.None, why);

    private static void Capture(Exception ex, List<string> codes, out string detail)
    {
        if (ex is XsltStaticException sx)
        {
            codes.AddRange(sx.Errors.Select(e => e.Code.LocalName));
            detail = string.Join("; ", sx.Errors.Select(e => e.Code.LocalName + ": " + e.Message));
        }
        else if (ex is XTransformException tx)
        {
            codes.Add(tx.ErrorCode.LocalName);
            detail = tx.ErrorCode.LocalName + ": " + tx.Message;
        }
        else
        {
            detail = "internal " + ex.GetType().Name + ": " + ex.Message;
        }
    }

    private static string Execute(XsltExecutable exe, XsltTestCase tc, XsltTestEnvironment? env, List<XsltTestParam> parameters, XsltRunCapture capture, XsltTestSet set)
    {
        XsltTransformer transformer = exe.CreateTransformer();
        transformer.BaseOutputUri = XsltRunCapture.BaseOutputUri;
        transformer.MessageListener = capture.Messages.Add;
        transformer.ResultDocumentHandler = capture;

        // A test that does not ask for serialization compares the result tree, which the harness reads as XML whatever the output method.
        transformer.ForceXmlPrincipal = !tc.RequiresSerialization;

        if (tc.InitialTemplate is not null)
        {
            transformer.InitialTemplate = ResolveName(tc.InitialTemplate, "name");
        }

        if (tc.InitialMode is not null)
        {
            transformer.InitialMode = ResolveName(tc.InitialMode, "name");
        }

        foreach (XsltTestParam p in parameters)
        {
            if (p.Select is null)
            {
                throw new SkipException("parameter without select attribute");
            }

            XdmSequence value = EvaluateSelect(p.Select, p.Element);
            try
            {
                transformer.SetParameter(ResolveName(p.Element, "name"), value);
            }
            catch (ArgumentException)
            {
                // Undeclared parameters are ignored (XSLT 2.0 §9.5).
            }
        }

        XsltTestSource? source = env?.Sources.FirstOrDefault(s => s.Role == ".");

        // The generated unicode-90 tests choose the general category they test by the name of their source document (docs/unicode-Cn.xml)
        // but never pass it to the stylesheet, whose parameter defaults to Ll, so each test would check the wrong class. Supply it here.
        if (string.Equals(set.Name, "unicode-90", StringComparison.Ordinal) && source?.File is not null)
        {
            string fileName = Path.GetFileNameWithoutExtension(source.File);
            if (fileName.StartsWith("unicode-", StringComparison.Ordinal))
            {
                transformer.SetParameter(new QName(string.Empty, string.Empty, "charclass"), XdmAtomicValue.String(fileName.Substring("unicode-".Length)));
            }
        }
        Stream? input = null;
        if (source is not null)
        {
            input = source.File is not null
                ? new MemoryStream(File.ReadAllBytes(source.File))
                : new MemoryStream(Encoding.UTF8.GetBytes(source.Content ?? string.Empty));
        }

        if (source is { File: null, Content: not null } && File.Exists(Path.Combine(set.Directory, "_" + set.Name + "-test-set.xml")))
        {
            // An inline source document takes the base URI of the catalog that holds it.
            transformer.InputBaseUri = new Uri(Path.Combine(set.Directory, "_" + set.Name + "-test-set.xml"));
        }

        if (source?.File is not null)
        {
            transformer.InputBaseUri = new Uri(source.File);
        }

        if (input is null && transformer.InitialTemplate is null)
        {
            throw new SkipException("no source document and no initial template");
        }

        using (input)
        using (MemoryStream output = new MemoryStream())
        {
            // A dedicated thread with a large stack: deeply recursive stylesheets must reach the
            // engine's own depth limit (XTDE0810) rather than overflow the thread-pool stack.
            Exception? failure = null;
            using CancellationTokenSource cts = new CancellationTokenSource(s_timeout);
            Thread worker = new Thread(
                () =>
                {
                    try
                    {
                        transformer.Transform(input, output, cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        failure = new TimeoutException("transformation timed out");
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                    }
                },
                256 * 1024 * 1024)
            {
                IsBackground = true,
            };
            worker.Start();

            // Cooperative cancellation stops the run at the next loop back-edge; the extra grace
            // period only covers code that never checks the token.
            if (!worker.Join(s_timeout + TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException("transformation timed out and did not respond to cancellation");
            }

            if (failure is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }

            return DecodeOutput(output.ToArray());
        }
    }

    // The principal result as text. UTF-16 and UTF-32 output starts with a byte-order mark; otherwise the encoding of the XML declaration is used, and UTF-8 when there is none.
    private static string DecodeOutput(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        // An XML declaration names the encoding of the bytes that follow (a serialized result in ISO-8859-1 is not UTF-8).
        string head = Encoding.GetEncoding(28591).GetString(bytes, 0, Math.Min(bytes.Length, 200));
        System.Text.RegularExpressions.Match declared = System.Text.RegularExpressions.Regex.Match(head, @"^<\?xml[^>]*?encoding\s*=\s*[""']([A-Za-z0-9._-]+)[""']");
        if (declared.Success)
        {
            try
            {
                Encoding encoding = Encoding.GetEncoding(declared.Groups[1].Value);
                if (!(encoding is UTF8Encoding))
                {
                    return encoding.GetString(bytes);
                }
            }
            catch (ArgumentException)
            {
                // An encoding this runtime does not know: read the bytes as UTF-8, as before.
            }
        }

        return new UTF8Encoding(false).GetString(bytes);
    }

    private static QName ResolveName(XElement el, string attribute)
    {
        string raw = ((string?)el.Attribute(attribute) ?? string.Empty).Trim();
        if (raw.StartsWith("Q{", StringComparison.Ordinal))
        {
            int close = raw.IndexOf('}', StringComparison.Ordinal);
            return new QName(raw.Substring(2, close - 2), raw.Substring(close + 1));
        }

        int colon = raw.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return new QName(raw);
        }

        string prefix = raw.Substring(0, colon);
        XNamespace ns = el.GetNamespaceOfPrefix(prefix) ?? XNamespace.None;
        return new QName(prefix, ns.NamespaceName, raw.Substring(colon + 1));
    }

    internal static DictionaryNamespaceResolver NamespacesOf(XElement el)
    {
        Dictionary<string, string> prefixes = new Dictionary<string, string>(s_defaultPrefixes, StringComparer.Ordinal);
        foreach (XElement e in el.AncestorsAndSelf().Reverse())
        {
            foreach (XAttribute a in e.Attributes().Where(a => a.IsNamespaceDeclaration))
            {
                prefixes[a.Name.Namespace == XNamespace.None ? string.Empty : a.Name.LocalName] = a.Value;
            }
        }

        prefixes.Remove(string.Empty);
        return new DictionaryNamespaceResolver(prefixes);
    }

    private static XdmSequence EvaluateSelect(string select, XElement context)
    {
        CompiledExpression compiled = XPathCompiler.ParseAndCompile(
            select,
            SourceSpan.None,
            NamespacesOf(context),
            BuiltInFunctionLibrary.Instance);

        RunState run = new RunState();
        DynamicContext ctx = DynamicContext.Root(run).WithFrame(compiled.SlotCount);
        IXdmIterator iter = compiled.Root.Iterate(ctx);
        List<XdmItem> items = new List<XdmItem>();
        XdmItem? item;
        while ((item = iter.Next()) != null)
        {
            items.Add(item);
        }

        return XdmSequence.From(items);
    }

    private sealed class SkipException : Exception
    {
        public SkipException(string message)
            : base(message)
        {
        }
    }
}

/// <summary>What a run produced: serialized output, or error codes.</summary>
internal sealed class XsltActual
{
    public XsltActual(string? output, IReadOnlyList<string> errorCodes, string? errorDetail, string setDirectory)
    {
        Output = output;
        ErrorCodes = errorCodes;
        ErrorDetail = errorDetail;
        SetDirectory = setDirectory;
    }

    public string? Output { get; }
    public IReadOnlyList<string> ErrorCodes { get; }
    public string? ErrorDetail { get; }
    public string SetDirectory { get; }

    /// <summary>The messages and secondary result documents the run produced.</summary>
    public XsltRunCapture? Capture { get; init; }

    /// <summary>The base URI of the output when it is a secondary result document.</summary>
    public string? BaseUri { get; init; }
}

/// <summary>
/// Checks XSLT result assertions. The QT3 comparer works on XdmSequence results of an XPath
/// expression; XSLT results are serialized documents, so the XSLT-specific assertions
/// (assert-xml, assert, assert-string-value, serialization-matches) are handled here and
/// error / any-of / all-of follow the same shape as Qt3ResultComparer.
/// </summary>
internal static class XsltResultComparer
{
    public static (bool Passed, string? Detail) Check(XElement? assertion, XsltActual actual)
    {
        if (assertion is null)
        {
            return (false, "empty <result>");
        }

        switch (assertion.Name.LocalName)
        {
            case "error":
            case "assert-serialization-error":
            {
                string expected = (string?)assertion.Attribute("code") ?? "*";
                if (actual.ErrorCodes.Count == 0)
                {
                    return (false, $"expected error {expected} but the transformation succeeded");
                }

                return expected == "*" || actual.ErrorCodes.Contains(expected, StringComparer.Ordinal)
                    ? (true, null)
                    : (false, $"expected error {expected}, got {actual.ErrorDetail}");
            }

            case "not":
            {
                // The assertion holds when the one assertion inside it does not.
                XElement? inner = assertion.Elements().FirstOrDefault();
                if (inner is null)
                {
                    return (false, "not: no assertion inside");
                }

                (bool innerOk, _) = Check(inner, actual);
                return innerOk ? (false, "not: the assertion inside it holds") : (true, null);
            }

            case "all-of":
                foreach (XElement child in assertion.Elements())
                {
                    (bool ok, string? why) = Check(child, actual);
                    if (!ok)
                    {
                        return (false, why);
                    }
                }

                return (true, null);

            case "any-of":
            {
                List<string> whys = new List<string>();
                foreach (XElement child in assertion.Elements())
                {
                    (bool ok, string? why) = Check(child, actual);
                    if (ok)
                    {
                        return (true, null);
                    }

                    whys.Add(why ?? child.Name.LocalName);
                }

                return (false, "any-of: " + string.Join(" | ", whys));
            }

            case "assert-message":
            {
                // Satisfied when at least one message satisfies every assertion inside it.
                XsltRunCapture? capture = actual.Capture;
                if (capture is null || capture.Messages.Count == 0)
                {
                    return (false, "expected a message but xsl:message produced none");
                }

                List<string> whys = new List<string>();
                foreach (XsltMessage message in capture.Messages)
                {
                    XsltActual asMessage = new XsltActual(XsltRunCapture.Serialize(message), Array.Empty<string>(), null, actual.SetDirectory);
                    foreach (XElement inner in assertion.Elements())
                    {
                        (bool ok, string? why) = Check(inner, asMessage);
                        if (ok)
                        {
                            return (true, null);
                        }

                        whys.Add(why ?? inner.Name.LocalName);
                    }
                }

                return (false, "no message matched: " + string.Join(" | ", whys));
            }

            case "assert-result-document":
            {
                string uri = (string?)assertion.Attribute("uri") ?? string.Empty;
                string? text = actual.Capture?.DocumentText(uri);
                if (text is null)
                {
                    return (false, $"no result document was written to '{uri}'");
                }

                XsltActual asDocument = new XsltActual(text, Array.Empty<string>(), null, actual.SetDirectory) { BaseUri = new Uri(XsltRunCapture.BaseOutputUri, uri).AbsoluteUri };
                foreach (XElement inner in assertion.Elements())
                {
                    (bool ok, string? why) = Check(inner, asDocument);
                    if (!ok)
                    {
                        return (false, $"result document '{uri}': {why}");
                    }
                }

                return (true, null);
            }
        }

        if (actual.Output is null)
        {
            return (false, "expected a result but got " + (actual.ErrorDetail ?? "an error"));
        }

        switch (assertion.Name.LocalName)
        {
            case "assert-xml":
                return AssertXml(assertion, actual);

            case "assert-string-value":
                return AssertStringValue(assertion, actual);

            case "assert":
                return AssertXPath(assertion, actual);

            case "serialization-matches":
                return SerializationMatches(assertion, actual);

            case "assert-serialization":
                return AssertSerialization(assertion, actual);

            default:
                return (false, $"unsupported: assertion '{assertion.Name.LocalName}'");
        }
    }

    // ── assert-xml ───────────────────────────────────────────────────────────

    private static (bool, string?) AssertXml(XElement assertion, XsltActual actual)
    {
        string? file = (string?)assertion.Attribute("file");
        string expected = file is not null
            ? File.ReadAllText(Path.GetFullPath(Path.Combine(actual.SetDirectory, file))).Replace("\r\n", "\n")
            : assertion.Value;

        XElement? e = ParseFragment(expected);
        XElement? a = ParseFragment(actual.Output!);
        if (e is not null && a is not null)
        {
            return Canonical(e, a) ? (true, null) : (false, $"XML differs. Expected: {Trunc(expected)} Actual: {Trunc(actual.Output!)}");
        }

        return string.Equals(expected.Trim(), actual.Output!.Trim(), StringComparison.Ordinal)
            ? (true, null)
            : (false, $"text differs. Expected: {Trunc(expected)} Actual: {Trunc(actual.Output!)}");
    }

    private static XElement? ParseFragment(string text)
    {
        string stripped = Regex.Replace(text, @"^\s*<\?xml[^>]*\?>", string.Empty);
        stripped = Regex.Replace(stripped, @"<!DOCTYPE[^>\[]*(\[[^\]]*\])?>", string.Empty);
        stripped = stripped.Trim();
        try
        {
            // Character checks are off so XML 1.1 text (character references to control characters) compares as it is written.
            XmlReaderSettings settings = new XmlReaderSettings { CheckCharacters = false, DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            using XmlReader reader = XmlReader.Create(new StringReader("<wrapper>" + stripped + "</wrapper>"), settings);
            return XElement.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    // The children of an element that has element children, without its white-space-only text: the catalog compares results
    // regardless of the white space between elements (for-each-group-085 expects no white space where the source document has some).
    private static List<XNode> SignificantNodes(XElement element)
    {
        List<XNode> nodes = element.Nodes().ToList();
        if (nodes.Any(n => n is XElement))
        {
            nodes.RemoveAll(n => n is XText text && string.IsNullOrWhiteSpace(text.Value));
        }

        return nodes;
    }

    private static bool Canonical(XElement a, XElement b)
    {
        if (a.Name != b.Name)
        {
            return false;
        }

        List<XAttribute> aa = a.Attributes().Where(x => !x.IsNamespaceDeclaration).OrderBy(x => x.Name.ToString(), StringComparer.Ordinal).ToList();
        List<XAttribute> ba = b.Attributes().Where(x => !x.IsNamespaceDeclaration).OrderBy(x => x.Name.ToString(), StringComparer.Ordinal).ToList();
        if (aa.Count != ba.Count)
        {
            return false;
        }

        for (int i = 0; i < aa.Count; i++)
        {
            if (aa[i].Name != ba[i].Name || aa[i].Value != ba[i].Value)
            {
                return false;
            }
        }

        List<XNode> an = SignificantNodes(a);
        List<XNode> bn = SignificantNodes(b);
        if (an.Count != bn.Count)
        {
            return false;
        }

        for (int i = 0; i < an.Count; i++)
        {
            switch (an[i])
            {
                case XElement ae when bn[i] is XElement be:
                    if (!Canonical(ae, be))
                    {
                        return false;
                    }

                    break;
                case XText at when bn[i] is XText bt:
                    if (at.Value != bt.Value)
                    {
                        return false;
                    }

                    break;
                case XComment ac when bn[i] is XComment bc:
                    if (ac.Value != bc.Value)
                    {
                        return false;
                    }

                    break;
                case XProcessingInstruction ap when bn[i] is XProcessingInstruction bp:
                    if (ap.Target != bp.Target || ap.Data != bp.Data)
                    {
                        return false;
                    }

                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    // ── assert-serialization ─────────────────────────────────────────────────

    // The serialized result equals the expected text, or, when both are XML, is the same document.
    private static (bool, string?) AssertSerialization(XElement assertion, XsltActual actual)
    {
        string? file = (string?)assertion.Attribute("file");
        string expected = file is not null
            ? File.ReadAllText(Path.GetFullPath(Path.Combine(actual.SetDirectory, file))).Replace("\r\n", "\n")
            : assertion.Value;
        if (string.Equals(expected.Trim(), actual.Output!.Trim(), StringComparison.Ordinal))
        {
            return (true, null);
        }

        XElement? e = ParseFragment(expected);
        XElement? a = ParseFragment(actual.Output!);
        return e is not null && a is not null && Canonical(e, a)
            ? (true, null)
            : (false, $"serialization differs. Expected: {Trunc(expected)} Actual: {Trunc(actual.Output!)}");
    }

    // ── assert-string-value ──────────────────────────────────────────────────

    private static (bool, string?) AssertStringValue(XElement assertion, XsltActual actual)
    {
        string text = StringValueOf(actual.Output!);
        string expected = assertion.Value;
        // catalog-schema.xsd: normalize-space defaults to true for assert-string-value.
        if (!string.Equals((string?)assertion.Attribute("normalize-space"), "false", StringComparison.Ordinal))
        {
            text = Regex.Replace(text.Trim(), @"\s+", " ");
            expected = Regex.Replace(expected.Trim(), @"\s+", " ");
        }

        return text == expected ? (true, null) : (false, $"string value differs. Expected: {Trunc(expected)} Actual: {Trunc(text)}");
    }

    private static string StringValueOf(string output)
    {
        XElement? wrapped = ParseFragment(output);
        return wrapped is null ? output : wrapped.Value;
    }

    // ── assert (XPath over the result document) ──────────────────────────────

    private static (bool, string?) AssertXPath(XElement assertion, XsltActual actual)
    {
        string expr = assertion.Value.Trim();
        NamePool pool = new NamePool();
        XdmNode doc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                ConformanceLevel = ConformanceLevel.Fragment,
                CheckCharacters = false,
            };
            // XML 1.1 output is read as 1.0 with the character checks off.
            string outputText = Regex.Replace(actual.Output!, @"^(\s*<\?xml\s+version\s*=\s*[""'])1\.1", "${1}1.0");
            using StringReader sr = new StringReader(outputText);
            using XmlReader reader = XmlReader.Create(sr, settings, actual.BaseUri);
            doc = XTransform.Xslt.XsltInput.Load(reader, pool);
        }
        catch (Exception ex)
        {
            return (false, "result is not XML for assert: " + ex.Message);
        }

        try
        {
            QName resultVar = new QName("result");
            CompiledExpression compiled = XPathCompiler.ParseAndCompile(
                "boolean(" + expr + ")",
                SourceSpan.None,
                XsltTestRunner.NamespacesOf(assertion),
                BuiltInFunctionLibrary.Instance,
                new Dictionary<QName, SequenceType> { [resultVar] = SequenceType.AnySequence });

            RunState run = new RunState();
            DynamicContext ctx = DynamicContext.Root(run).WithFrame(compiled.SlotCount);
            if (compiled.SlotCount > 0)
            {
                ctx.LocalFrame[0] = XdmSequence.Of(doc);
            }

            ctx = ctx.WithContextItem(doc, 1, 1);
            XdmItem? item = compiled.Root.Iterate(ctx).Next();
            return item is not null && item.GetStringValue() == "true"
                ? (true, null)
                : (false, $"assert was false: {Trunc(expr)}");
        }
        catch (XTransformException ex)
        {
            return (false, $"assert evaluation failed: {ex.ErrorCode.LocalName}: {ex.Message}");
        }
    }

    // ── serialization-matches ────────────────────────────────────────────────

    private static (bool, string?) SerializationMatches(XElement assertion, XsltActual actual)
    {
        string? file = (string?)assertion.Attribute("file");
        string pattern = file is not null
            ? File.ReadAllText(Path.GetFullPath(Path.Combine(actual.SetDirectory, file)))
            : assertion.Value;
        string flags = (string?)assertion.Attribute("flags") ?? string.Empty;
        RegexOptions opts = RegexOptions.None;
        if (flags.Contains('i', StringComparison.Ordinal))
        {
            opts |= RegexOptions.IgnoreCase;
        }

        if (flags.Contains('s', StringComparison.Ordinal))
        {
            opts |= RegexOptions.Singleline;
        }

        if (flags.Contains('m', StringComparison.Ordinal))
        {
            opts |= RegexOptions.Multiline;
        }

        if (flags.Contains('x', StringComparison.Ordinal))
        {
            opts |= RegexOptions.IgnorePatternWhitespace;
        }

        try
        {
            return Regex.IsMatch(actual.Output!, pattern, opts)
                ? (true, null)
                : (false, $"output does not match /{Trunc(pattern)}/: {Trunc(actual.Output!)}");
        }
        catch (ArgumentException ex)
        {
            return (false, "unsupported: regex not translatable: " + ex.Message);
        }
    }

    // XTRANSFORM_XSLT_TRUNC=<n> widens the expected/actual excerpts in failure messages (default 160).
    private static readonly int s_truncLength =
        int.TryParse(Environment.GetEnvironmentVariable("XTRANSFORM_XSLT_TRUNC"), out int t) && t > 0 ? t : 160;

    private static string Trunc(string s) => s.Length <= s_truncLength ? s : string.Concat(s.AsSpan(0, s_truncLength), "…");
}
