# Migrating from `XslCompiledTransform`

`XTransform.Compat.XslCompiledTransform` has the members of `System.Xml.Xsl.XslCompiledTransform` that code uses
(`Load`, `Transform`, `OutputSettings`, with `XsltArgumentList`, `XsltSettings` and `XmlResolver`), and runs the stylesheet on
XTransform. A program that uses .NET's class today can usually switch by changing one `using`. This page says how, what stays
the same, and what you may see change. Every C# sample is compiled and run by the test project
(`tests/XTransform.Tests/Docs/DocSamples.cs`).

Two kinds of change are possible, and they are kept apart below:

* **The API differs** from the framework class (a few exceptions, `msxsl:script`, the default resolver).
* **The engine differs.** XTransform implements XSLT 2.0. A `version="1.0"` stylesheet runs in XSLT 2.0
  *backwards-compatible mode*, which reproduces most XSLT 1.0 behaviour but not all of it.

## Step by step

1. Reference the `XTransform.Compat` package (it brings the engine with it).
2. Point your code at the new class. `XsltArgumentList` and `XsltSettings` stay in `System.Xml.Xsl`, so a file that needs both
   namespaces would see `XslCompiledTransform` as ambiguous. An alias settles it:

<!-- sample: compat-using -->
```csharp
using System.Xml.Xsl;
using XslCompiledTransform = XTransform.Compat.XslCompiledTransform;
```

3. Leave the rest of the code as it is:

<!-- sample: compat-migrate -->
```csharp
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
```

4. Run your tests, and compare the output as XML rather than as bytes (differences 6 to 9 below change only the
   serialization).

To use XSLT 2.0 features, change the stylesheet to `version="2.0"`, or move to `XsltCompiler` and `XsltTransformer` (the
[user guide](user-guide.md)), which give you parameters of any XDM type, an initial template or mode, result documents,
messages and extension functions written against the XDM types.

## What is the same

The parity corpus (`tests/XTransform.Tests/Stylesheets/Xslt10Parity`, run by `eng/check-parity.sh`) holds 51 stylesheets whose
output was produced by .NET Framework's `XslCompiledTransform`. 39 give the same bytes. The areas that matched: template
matching and priorities, modes, `xsl:apply-imports`, `xsl:import`/`xsl:include`, built-in rules, named templates, parameters,
variable scope, result tree fragments, keys and grouping, `xsl:number`, `xsl:copy`/`xsl:copy-of`, `xsl:element` and
`xsl:attribute`, comments and processing instructions, `xsl:strip-space`, `xsl:message`, `document()`, `id()`, `current()`,
`generate-id()`, the string, number and boolean functions, node-set comparison, and `xsl:output` for `text` and `xml`.

Parameters (string, number, boolean, node-set), extension objects, `msxsl:node-set()`, `OutputSettings`, a `documentResolver`
given to `Transform`, input from an `XPathDocument` and `XsltSettings.TrustedXslt` on a stylesheet with no script also behave
as in the framework.

## What differs in the API

| What | .NET Framework | `XTransform.Compat` | What to do |
| --- | --- | --- | --- |
| `document()` with no resolver | an `XmlUrlResolver`: files and the network | local files only, no network | pass your own `XmlResolver` to `Transform` if you need the network |
| `msxsl:script` | compiled when `XsltSettings.EnableScript` is true | `Load` throws `NotSupportedException` when `EnableScript` is true and the stylesheet has a script block; otherwise the block is ignored | move the script into an extension object (`XsltArgumentList.AddExtensionObject`) |
| exception classes | `XslLoadException` from `Load`, `XslTransformException` from `Transform` | `XsltCompileException` and `XsltException`; the engine's exception, with its error code, is the inner exception | catch `XsltException`, which all of them derive from |
| an extension object with several overloads of one name and arity | the call fails whatever the arguments | the overload that suits the argument types best is called | nothing; code that worked has one overload per name and arity |

## What differs in the engine

These are the differences between the XSLT 1.0 behaviour and XSLT 2.0's backwards-compatible mode. They come from the
specifications, not from a choice made here, and each has a stylesheet fix. The full table, with the case that shows each
one, is [compat-differences.md](compat-differences.md).

| Area | You may see | What to do |
| --- | --- | --- |
| Numbers | A double of 1e6 or more is written as `2.0E6`, `1 div 0` as `INF`, `-0` stays `-0`; a decimal literal keeps all its digits; `number('1e3')` is `1000`; `sum()` of non-numbers is an error (`FORG0001`), not `NaN` | write totals with `format-number()`; test for `NaN` before `sum()` if the data can be dirty |
| `format-number()` | ties round to even (`2.5` gives `2`) | `round()` first if you need half-up |
| `system-property('xsl:version')` | `2.0`, where it was `1` | test `>= 2`, not `= 1` |
| Sequences | adjacent atomic values from `xsl:copy-of` are separated by a space (`text 2`) | use `xsl:value-of` or `xsl:text` for each piece |
| Sorting | with no `lang` or `collation`, `xsl:sort` uses code point order, not the current culture's | set `lang`, `collation` or `default-collation` |
| HTML output | no indentation by default; `<meta>` in lower case; `<!DOCTYPE HTML PUBLIC …>` | add `indent="yes"` for indentation |
| XML output | namespace declarations come before the attributes, in declaration order; an attribute set keeps its own order; the encoding in the declaration is written as in `xsl:output` (`UTF-8`) | none; compare with an XML-aware tool |
| Static errors | `1 < 2 < 3` is an error; `version="1.1"` with an unknown instruction is an error, not ignored | fix the stylesheet |

## If something else differs

A difference not on this page is a finding: the parity corpus is the evidence for what is listed, and a stylesheet outside it
may show more. Report it with the stylesheet, the input, the output of `XslCompiledTransform` and the output of
XTransform. The behaviour the specifications leave to the processor is recorded in
[implementation-defined.md](implementation-defined.md).
