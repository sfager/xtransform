# XTransform user guide

XTransform runs XSLT 2.0 stylesheets (and XSLT 1.0 stylesheets in backwards-compatible mode) on .NET. This guide covers
compiling a stylesheet, running it, parameters, extension functions, output and errors. Every C# sample in it is part of the
test project (`tests/XTransform.Tests/Docs/DocSamples.cs`), compiled and run by `DocSamplesTests`, so the code shown here
builds and gives the result in its comment.

The samples assume these namespaces; the engine's types are in `XTransform` and the data-model types (`QName`, `XdmSequence`,
`XdmAtomicValue`, the exceptions) are in `XTransform.Xdm`:

<!-- sample: guide-using -->
```csharp
using System.IO;
using System.Xml;
using XTransform;
using XTransform.Xdm;
```

Other pages: [CLI reference](cli.md), [migrating from `XslCompiledTransform`](migration-guide.md),
[behaviour the specifications leave to the processor](implementation-defined.md).

## The shape of the API

* `XsltCompiler` turns a stylesheet into an `XsltExecutable`. Compiling is the expensive step. **An `XsltExecutable` is
  immutable and thread-safe**; compile once and keep it.
* `XsltExecutable.CreateTransformer()` makes an `XsltTransformer`, one per run. A transformer is cheap, holds the parameters
  and options of a run, and is **not thread-safe**.
* Results are written to a `Stream`, a `TextWriter` or an `XmlWriter`, or returned as an `XdmSequence`.

## Compile and transform

Files, as in the README:

<!-- sample: quickstart -->
```csharp
XsltCompiler compiler = new XsltCompiler();
XsltExecutable executable = compiler.Compile(new Uri(Path.GetFullPath("style.xsl")));
using FileStream input = File.OpenRead("in.xml");
using FileStream output = File.Create("out.xml");
executable.CreateTransformer().Transform(input, output);
```

`Compile(Uri)` reads the stylesheet and resolves `xsl:include` and `xsl:import` against its URI. A stylesheet that comes from
elsewhere is compiled from a `TextReader` or an `XmlReader`; give a base URI as the second argument if it has includes or
imports with relative paths.

<!-- sample: transform-strings -->
```csharp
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
```

The source document is an `XmlReader` or a `Stream`. A document read from a stream has no URI of its own, so `XsltTransformer.InputBaseUri` gives it one: the base URI and
document URI of the source tree. Set it to the file's URI; the CLI does this for you.
`TransformAsync(Stream, Stream, CancellationToken)` runs a transformation on a worker thread and stops when the token is
cancelled.

## Parameters

`SetParameter(QName, XdmSequence)` and `SetParameter(QName, XdmItem)` supply the value of a global `xsl:param`. The value
is converted to the declared `as` type by the function conversion rules (XSLT 2.0 §9.5), so an untyped or string value works
for a parameter declared `xs:integer`. A name the stylesheet does not declare is an `ArgumentException`;
`XsltExecutable.GlobalParameters` lists the names it does.

<!-- sample: parameters -->
```csharp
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
```

A parameter in a namespace is `new QName("urn:example", "name")`. `XdmAtomicValue` has a factory for each atomic type
(`String`, `Integer`, `Decimal`, `Double`, `Boolean`, `DateTimeValue`, `AnyUri`, …). The transformer can be reused; a value
stays set until it is replaced.

## Initial template and initial mode

With no source document, start from a named template. With one, start in a mode other than the default.

<!-- sample: initial-template -->
```csharp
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
```

<!-- sample: initial-mode -->
```csharp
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
```

A transformation needs a source document or an `InitialTemplate`; with neither, `Transform` throws
`InvalidOperationException`.

## Extension functions

A .NET function is made available to XPath by implementing `IExtensionFunction`: its name (in a non-empty namespace), the
declared argument and result types, and `Invoke`. Arguments arrive already converted to the declared types.

<!-- sample: extension-function-class -->
```csharp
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
```

Register it in the compiler options; the stylesheet binds the namespace to a prefix and calls it like any function. The
dictionary key is only a label; the function is registered under its own `Name`.

<!-- sample: extension-function-use -->
```csharp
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
```

The sample needs `System.Collections.Generic`. Extension functions can run for many source documents on many threads, so
keep them stateless.

## Output

`xsl:output` decides how the principal result is serialized. `XsltExecutable.OutputSettings` shows what the stylesheet
declared (the method, encoding, `indent`, `doctype-*`, `cdata-section-elements`, and so on).

<!-- sample: output-settings -->
```csharp
string stylesheet =
    "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
    "<xsl:output method='html' encoding='iso-8859-1' indent='yes'/>" +
    "<xsl:template match='/'><p>café</p></xsl:template>" +
    "</xsl:stylesheet>";
XsltExecutable executable = new XsltCompiler().Compile(new StringReader(stylesheet));
XsltOutputSettings settings = executable.OutputSettings;
string description = settings.Method + " " + settings.Encoding;
// description is html iso-8859-1
```

Which overload of `Transform` you use decides who owns the encoding:

| Destination | What governs the bytes or characters |
| --- | --- |
| `Transform(Stream?, Stream)` | `xsl:output`: its method, encoding and byte-order mark. The stream is left open. |
| `Transform(XmlReader?, TextWriter)` | `xsl:output` for the method and indentation; the writer's own encoding applies. |
| `Transform(XmlReader?, XmlWriter)` | the writer's settings, not `xsl:output`. |
| `TransformToSequence(XmlReader?)` | nothing is serialized; you get the items. |

<!-- sample: output-to-stream -->
```csharp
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
```

`TransformToSequence` returns the principal result as items, before serialization. A stylesheet that builds an element gives a sequence holding that element, which you read with the `XdmNode` members.

<!-- sample: result-sequence -->
```csharp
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
```

### Result documents and messages

`xsl:result-document` writes secondary results. Without an `IResultDocumentHandler` they are discarded and a warning is added
to `XsltTransformer.Warnings`; the engine never writes a file a stylesheet names unless the host asks for it. `href` is
resolved against `BaseOutputUri`. `xsl:message` output goes to `MessageListener`; without one it is discarded.

<!-- sample: result-documents-class -->
```csharp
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
```

<!-- sample: result-documents-use -->
```csharp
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
```

A message with `terminate="yes"` is delivered to the listener, then the run ends with the dynamic error `XTMM9000`.

## Files, includes and security

Everything the engine reads (`xsl:include`, `xsl:import`, `document()`, `doc()`) goes through an `IResourceResolver`; the
default reads local files. Supply your own to control which locations are allowed, or to serve resources from memory,
a database or a package.

<!-- sample: resource-resolver-class -->
```csharp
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
```

`Open` returns `null` for a resource that does not exist, and the engine raises the matching specification error; throw only
for a real I/O failure.

<!-- sample: resource-resolver-use -->
```csharp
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
```

Options that matter when the stylesheet or the source is not trusted:

| Option | Effect |
| --- | --- |
| `XsltCompilerOptions.ResourceResolver` | Decides what can be read at all. |
| `XsltCompilerOptions.AllowDocumentFunction = false` | `document()` raises `FOER0000`. |
| `XsltCompilerOptions.AllowExternalEntities` | Off by default. When on, the external DTD subset and external entities of a stylesheet module are read through the resolver. Source documents never read them. |
| `XsltCompilerOptions.TreatWarningsAsErrors` | A compile warning becomes a static error. |
| `XsltTransformer.MaxRecursionDepth` | Default 10,000; deeper template or function recursion raises `XTDE0810` instead of overflowing the stack. |

Stylesheet extension functions are only the ones you register: there is no script block and no way for a stylesheet to
reach a .NET type on its own.

## Errors

Errors carry the W3C error code (`XTSE0010`, `XTDE0040`, `FORG0001`, …), a message and a location. They follow decisions.md
D3:

| Exception | When | What it has |
| --- | --- | --- |
| `XsltStaticException` | `Compile` finds errors in the stylesheet. All of them are collected. | `Errors`: a `Diagnostic` each (`Code`, `Message`, `Location`, `Severity`) |
| `XPathDynamicException` (and its subclass `XsltDynamicException`) | an error while running | `ErrorCode`, `Location`; `XsltDynamicException` also has the `TemplateStack` |
| `XTransformException` | the base of all of them | `ErrorCode`, `Location` |

<!-- sample: static-errors -->
```csharp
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
```

Compare an error code with the constants in `XPathErrors` and `XsltErrors`, not with strings:

<!-- sample: dynamic-error -->
```csharp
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
```

`.NET` exceptions are for misuse of the API (an `ArgumentException` for an undeclared parameter, an
`InvalidOperationException` for a run with nothing to start from), never for anything a stylesheet can cause. A source
document that is not well-formed surfaces as an `XmlException`.

### Warnings

Non-fatal problems do not stop a run. `XsltCompiler.Warnings` lists those of the last `Compile`; `XsltTransformer.Warnings`
lists those of the last run (for example a result document discarded for want of a handler).

<!-- sample: warnings -->
```csharp
string stylesheet =
    "<xsl:stylesheet version='2.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>" +
    "<xsl:strip-space elements='a'/><xsl:preserve-space elements='a'/>" +
    "<xsl:template match='/'/>" +
    "</xsl:stylesheet>";
XsltCompiler compiler = new XsltCompiler();
compiler.Compile(new StringReader(stylesheet));
string code = compiler.Warnings[0].Code.LocalName;
// code is XTRE0270; compiler.Warnings lists the warnings of the last Compile
```

## Known limits

* **Not schema-aware.** `import schema`, `xsl:import-schema` and typed validation are out of scope for version 1.
* **No XSLT 3.0 or XPath 3.x**, even where a feature looks harmless.
* **A host cannot build an `XdmNode`.** Parameters can be atomic values and sequences of them; there is no public way yet to
  pass a document. A stylesheet can load one with `document()` through your resolver.
* **`collection()`** has no resolver hook of its own yet.

The conformance numbers and the cases that still fail are in `tests/XTransform.Conformance/known-failures/`, and each choice
the specifications leave open is in [implementation-defined.md](implementation-defined.md).
