// <sample name="guide-using">
using System.IO;
using System.Xml;
using XTransform;
using XTransform.Xdm;
// </sample>
// <sample name="compat-using">
using System.Xml.Xsl;
using XslCompiledTransform = XTransform.Compat.XslCompiledTransform;
// </sample>
using System;
using System.Collections.Generic;

namespace XTransform.Tests.Docs;

/// <summary>
/// The C# samples of README.md, docs/user-guide.md and docs/migration-guide.md (P5-12). Each region between
/// <c>// &lt;sample name="..."&gt;</c> and <c>// &lt;/sample&gt;</c> is quoted verbatim in the documents under the same name;
/// <see cref="DocSamplesTests"/> runs every sample and checks that the documents still show exactly this code.
/// </summary>
internal static class DocSamples
{
    // Run in a directory holding style.xsl and in.xml.
    internal static void Quickstart()
    {
        {
            // <sample name="quickstart">
            XsltCompiler compiler = new XsltCompiler();
            XsltExecutable executable = compiler.Compile(new Uri(Path.GetFullPath("style.xsl")));
            using FileStream input = File.OpenRead("in.xml");
            using FileStream output = File.Create("out.xml");
            executable.CreateTransformer().Transform(input, output);
            // </sample>
        }
    }

    internal static string TransformStrings()
    {
        // <sample name="transform-strings">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output omit-xml-declaration='yes'/>" +
            "<xsl:template match='/list'><ul><xsl:for-each select='item'><li><xsl:value-of select='.'/></li></xsl:for-each></ul></xsl:template>" +
            "</xsl:stylesheet>";
        XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));

        using XmlReader input = XmlReader.Create(new StringReader("<list><item>a</item><item>b</item></list>"));
        StringWriter result = new StringWriter();
        executable.CreateTransformer().Transform(input, result);
        // result.ToString() is <ul><li>a</li><li>b</li></ul>
        // </sample>
        return result.ToString();
    }

    internal static string Parameters()
    {
        // <sample name="parameters">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='text'/>" +
            "<xsl:param name='greeting' select=\"'hello'\"/>" +
            "<xsl:param name='count' select='1'/>" +
            "<xsl:template match='/'><xsl:value-of select='$greeting, $count + 1'/></xsl:template>" +
            "</xsl:stylesheet>";
        XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));

        XsltTransformer transformer = executable.CreateTransformer();
        transformer.SetParameter(new QName("greeting"), XdmAtomicValue.String("welcome"));
        transformer.SetParameter(new QName("count"), XdmAtomicValue.Integer(41));

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        StringWriter result = new StringWriter();
        transformer.Transform(input, result);
        // result.ToString() is welcome 42
        // </sample>
        return result.ToString();
    }

    internal static string InitialTemplate()
    {
        // <sample name="initial-template">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='text'/>" +
            "<xsl:template name='main'>started</xsl:template>" +
            "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(stylesheet)).CreateTransformer();
        transformer.InitialTemplate = new QName("main");

        StringWriter result = new StringWriter();
        transformer.Transform((XmlReader?)null, result);
        // result.ToString() is started
        // </sample>
        return result.ToString();
    }

    internal static string InitialMode()
    {
        // <sample name="initial-mode">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='text'/>" +
            "<xsl:template match='/'>full</xsl:template>" +
            "<xsl:template match='/' mode='summary'>short</xsl:template>" +
            "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(stylesheet)).CreateTransformer();
        transformer.InitialMode = new QName("summary");

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        StringWriter result = new StringWriter();
        transformer.Transform(input, result);
        // result.ToString() is short
        // </sample>
        return result.ToString();
    }

    // <sample name="extension-function-class">
    /// <summary>xt:triple(n) returns n * 3.</summary>
    private sealed class Triple : IExtensionFunction
    {
        private static readonly SequenceType s_integer =
            new SequenceType(ItemType.Atomic(XdmTypeCode.Integer), Occurrence.ExactlyOne);

        public QName Name { get; } = new QName("urn:example:xt", "triple");

        public IReadOnlyList<SequenceType> ArgumentTypes { get; } = new[] { s_integer };

        public SequenceType ResultType => s_integer;

        public XdmSequence Invoke(IReadOnlyList<XdmSequence> arguments)
        {
            long n = ((XdmAtomicValue)arguments[0][0]).AsInt64();
            return XdmSequence.Of(XdmAtomicValue.Integer(n * 3));
        }
    }
    // </sample>

    internal static string ExtensionFunction()
    {
        // <sample name="extension-function-use">
        XsltCompiler compiler = new XsltCompiler(new XsltCompilerOptions
        {
            ExtensionFunctions = new Dictionary<string, IExtensionFunction> { ["triple"] = new Triple() },
        });
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xt='urn:example:xt'>" +
            "<xsl:output method='text'/>" +
            "<xsl:template match='/'><xsl:value-of select='xt:triple(14)'/></xsl:template>" +
            "</xsl:stylesheet>";

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        StringWriter result = new StringWriter();
        compiler.Compile(new StringReader(stylesheet)).CreateTransformer().Transform(input, result);
        // result.ToString() is 42
        // </sample>
        return result.ToString();
    }

    internal static string OutputSettings()
    {
        // <sample name="output-settings">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='html' encoding='iso-8859-1' indent='yes'/>" +
            "<xsl:template match='/'><p>café</p></xsl:template>" +
            "</xsl:stylesheet>";
        XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));
        XsltOutputSettings settings = executable.OutputSettings;
        string description = settings.Method + " " + settings.Encoding;
        // description is html iso-8859-1
        // </sample>
        return description;
    }

    internal static byte[] OutputToStream()
    {
        // <sample name="output-to-stream">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='text' encoding='iso-8859-1'/>" +
            "<xsl:template match='/'>café</xsl:template>" +
            "</xsl:stylesheet>";
        XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));

        using MemoryStream input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<doc/>"));
        using MemoryStream output = new MemoryStream();
        executable.CreateTransformer().Transform(input, output);
        // output holds the bytes 63 61 66 E9: the stream form applies the encoding of xsl:output
        // </sample>
        return output.ToArray();
    }

    internal static string ResultSequence()
    {
        // <sample name="result-sequence">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template match='/'><total><xsl:value-of select='1 + 2'/></total></xsl:template>" +
            "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(stylesheet)).CreateTransformer();

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        XdmSequence result = transformer.TransformToSequence(input);
        XdmNode element = (XdmNode)result[0];
        string description = element.NodeName!.Value.LocalName + " " + element.GetStringValue();

        // description is total 3: the sequence holds the element the stylesheet built
        // </sample>
        return description;
    }

    // <sample name="result-documents-class">
    /// <summary>Keeps the secondary results of xsl:result-document in memory, by file name.</summary>
    private sealed class InMemoryResults : IResultDocumentHandler
    {
        public Dictionary<string, MemoryStream> Documents { get; } = new Dictionary<string, MemoryStream>();

        public Stream Open(Uri href)
        {
            MemoryStream stream = new MemoryStream();
            Documents[Path.GetFileName(href.LocalPath)] = stream;
            return stream;
        }

        public void Close(Uri href, Stream stream)
        {
            // The stream stays readable: MemoryStream.ToArray works after Dispose.
        }
    }
    // </sample>

    internal static string ResultDocumentsAndMessages(out string messageText)
    {
        // <sample name="result-documents-use">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template match='/'><main/>" +
            "<xsl:message>writing a second document</xsl:message>" +
            "<xsl:result-document href='second.xml'><second/></xsl:result-document></xsl:template>" +
            "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(stylesheet)).CreateTransformer();

        InMemoryResults results = new InMemoryResults();
        List<string> messages = new List<string>();
        transformer.ResultDocumentHandler = results;
        transformer.BaseOutputUri = new Uri("file:///results/");
        transformer.MessageListener = message => messages.Add(message.Text);

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        transformer.Transform(input, new StringWriter());
        string second = System.Text.Encoding.UTF8.GetString(results.Documents["second.xml"].ToArray());
        // second holds <second/> and messages[0] is "writing a second document"
        // </sample>
        messageText = messages[0];
        return second;
    }

    internal static List<string> StaticErrors()
    {
        // <sample name="static-errors">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:template match='/'><xsl:bogus/></xsl:template>" +
            "</xsl:stylesheet>";
        List<string> problems = new List<string>();
        try
        {
            new XsltCompiler().Compile(new StringReader(stylesheet));
        }
        catch (XsltStaticException ex)
        {
            foreach (Diagnostic diagnostic in ex.Errors)
            {
                problems.Add(diagnostic.Code.LocalName + " at line " + diagnostic.Location.Line + ": " + diagnostic.Message);
            }
        }
        // problems[0] starts with XTSE0010
        // </sample>
        return problems;
    }

    internal static string DynamicError()
    {
        // <sample name="dynamic-error">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema'>" +
            "<xsl:template match='/'><xsl:value-of select=\"xs:integer('abc')\"/></xsl:template>" +
            "</xsl:stylesheet>";
        XsltTransformer transformer = new XsltCompiler().Compile(new StringReader(stylesheet)).CreateTransformer();

        string code = "none";
        try
        {
            using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
            transformer.Transform(input, new StringWriter());
        }
        catch (XPathDynamicException ex) when (ex.ErrorCode == XPathErrors.FORG0001)
        {
            code = ex.ErrorCode.LocalName;
        }
        // code is FORG0001
        // </sample>
        return code;
    }

    internal static string Warnings()
    {
        // <sample name="warnings">
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:strip-space elements='a'/><xsl:preserve-space elements='a'/>" +
            "<xsl:template match='/'/>" +
            "</xsl:stylesheet>";
        XsltCompiler compiler = new XsltCompiler();
        compiler.Compile(new StringReader(stylesheet));
        string code = compiler.Warnings[0].Code.LocalName;
        // code is XTRE0270; compiler.Warnings lists the warnings of the last Compile
        // </sample>
        return code;
    }

    // <sample name="resource-resolver-class">
    /// <summary>Serves xsl:include, xsl:import and document() from a dictionary instead of the file system.</summary>
    private sealed class DictionaryResolver : IResourceResolver
    {
        private readonly Dictionary<string, string> _files;

        public DictionaryResolver(Dictionary<string, string> files) => _files = files;

        public Stream? Open(Uri uri)
        {
            string name = uri.Segments[uri.Segments.Length - 1];
            return _files.TryGetValue(name, out string? text) ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)) : null;
        }
    }
    // </sample>

    internal static string ResourceResolver()
    {
        // <sample name="resource-resolver-use">
        Dictionary<string, string> files = new Dictionary<string, string>
        {
            ["part.xsl"] =
                "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
                "<xsl:template match='/'>included</xsl:template></xsl:stylesheet>",
        };
        XsltCompiler compiler = new XsltCompiler(new XsltCompilerOptions { ResourceResolver = new DictionaryResolver(files) });
        string stylesheet =
            "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='text'/><xsl:include href='part.xsl'/>" +
            "</xsl:stylesheet>";
        XsltExecutable executable = compiler.Compile(new StringReader(stylesheet), new Uri("file:///virtual/main.xsl"));

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        StringWriter result = new StringWriter();
        executable.CreateTransformer().Transform(input, result);
        // result.ToString() is included
        // </sample>
        return result.ToString();
    }

    internal static string Compat()
    {
        // <sample name="compat-migrate">
        XslCompiledTransform transform = new XslCompiledTransform();
        using (XmlReader stylesheet = XmlReader.Create(new StringReader(
            "<xsl:stylesheet version='1.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
            "<xsl:output method='text'/><xsl:param name='n'/>" +
            "<xsl:template match='/'><xsl:value-of select='$n * 2'/></xsl:template></xsl:stylesheet>")))
        {
            transform.Load(stylesheet);
        }

        XsltArgumentList arguments = new XsltArgumentList();
        arguments.AddParam("n", string.Empty, 21);

        using XmlReader input = XmlReader.Create(new StringReader("<doc/>"));
        StringWriter result = new StringWriter();
        transform.Transform(input, arguments, result);
        // result.ToString() is 42
        // </sample>
        return result.ToString();
    }
}
