# Real-world stylesheets

Each directory without a leading underscore is one case: `style.xsl`, `input.xml` and `expected.out`. `expected.out` is
what a reference processor, `System.Xml.Xsl.XslCompiledTransform` of .NET Framework, writes for that pair
(`eng/generate-realworld-expected.ps1`, Windows PowerShell 5.1). The reference is an XSLT 1.0 processor, so every case is a
stylesheet that means the same under 1.0 and 2.0. `RealWorldStylesheetTests` runs this engine on each case. Run them with
`eng/check-realworld.sh` (they are `[Explicit]` in the normal unit run).

A case is compared **byte for byte** unless the table below says otherwise. Where it does, the output is compared after
`RealWorldNormaliser`, which removes only the differences the specifications leave to the processor.

| Case | Stylesheet | What it exercises | Comparison |
| --- | --- | --- | --- |
| `catalog-report` | hand-written | text output, string functions | bytes |
| `config-sanitizer` | hand-written | identity transform with overrides | bytes |
| `dita-task` | hand-written | modes, named templates, `xsl:with-param` | bytes |
| `docbook-article` | hand-written | sections, lists, inline markup, cross references | bytes |
| `order-invoice` | hand-written | keys, parameters, recursive totals | bytes |
| `schematron-include` | ISO Schematron `iso_dsdl_include.xsl` | `document()`, `xsl:copy`, processing instructions | normalised (encoding name, line breaks) |
| `schematron-expand` | ISO Schematron `iso_abstract_expand.xsl` | abstract patterns, parameters, `xsl:copy` | normalised (encoding name, line breaks) |
| `schematron-compile` | ISO Schematron `iso_svrl_for_xslt1.xsl` and its skeleton | a stylesheet that generates a stylesheet, namespace nodes, `xsl:namespace-alias` | normalised (encoding name, line breaks, indentation) |
| `schematron-validate` | the stylesheet `schematron-compile` writes (made by the reference) | a generated validator run on an order document | normalised (encoding name, line breaks) |
| `docbook-html-article` | DocBook XSL 1.79.2 `html/docbook.xsl` | 40 modules, `xsl:import`, external entities, `xsl:key`, `xsl:number`, `document()`, `generate-id()` | normalised (below) |
| `docbook-fo-book` | DocBook XSL 1.79.2 `fo/docbook.xsl` | the same, with a book, a table of contents and XSL-FO output | normalised (below) |

## Sources and licences

The third-party stylesheets are stored unchanged. A `style.xsl` that only holds an `xsl:import` of one of them runs it.

| Directory | Source | Licence |
| --- | --- | --- |
| `_docbook-xsl-1.79.2/` | DocBook XSL stylesheets (no namespace), release 1.79.2, `docbook-xsl-nons-1.79.2.zip` from https://github.com/docbook/xslt10-stylesheets/releases/tag/release%2F1.79.2. Only the files `html/docbook.xsl` and `fo/docbook.xsl` need (the `xsl:import` and `xsl:include` closure, with the generated `param.xsl` and `titlepage.templates.xsl` the release carries) and the files they load with `document()` (`common/l10n.xml`, `l10n.dtd`, `en.xml`) and `entities.ent`. | MIT, `_docbook-xsl-1.79.2/COPYING` |
| `_schematron/` | ISO Schematron, https://github.com/Schematron/schematron, commit `77dcd36c53d12ed786c144ece3b2af7694abdc56`, `trunk/schematron/code/`: `iso_dsdl_include.xsl`, `iso_abstract_expand.xsl`, `iso_svrl_for_xslt1.xsl`, `iso_schematron_skeleton_for_xslt1.xsl`. | MIT, `_schematron/LICENSE` |

The inputs (`input.xml`, `schematron-include/common.sch`) are written for this corpus.

## What the DocBook cases need

* **`XsltCompilerOptions.AllowExternalEntities`.** DocBook declares its entities in `../common/entities.ent` through an
  external parameter entity of the stylesheet. The cases turn the option on; it is off by default, and source documents never
  read external entities (decisions.md D2).
* **A reference run that tolerates a DOCTYPE.** .NET Framework refuses a document with a DOCTYPE when a stylesheet loads it
  with `document()`, and DocBook's `common/l10n.xml` has one. The generator reads such files through
  `eng/StripDoctypeResolver.cs`, which removes the DOCTYPE in memory. The files here are not changed.

## Differences that `RealWorldNormaliser` removes

Each is a choice the specifications leave to the processor. The normaliser is unit-tested (`RealWorldNormaliserTests`)
for what it removes and for what it must keep: a different element, attribute value or text is never hidden.

| Difference | Reference | This engine | Why it is allowed |
| --- | --- | --- | --- |
| Encoding name in the XML declaration, and in an HTML `<meta>` | `utf-8`, `iso-8859-1`, `<META …>` | `UTF-8`, `ISO-8859-1`, `<meta …>` | names are case-insensitive (XML 1.0 §4.3.3); HTML element names too |
| Line break of an indenting writer | CR LF on Windows | LF | Serialization 2.0 §7.1, `indent` is a hint |
| Order of attributes and namespace declarations | declarations after the attributes, attributes in the order a different attribute-set expansion gives | declarations first | the order of attributes and of namespace nodes is implementation-dependent (data model §6.2, §6.3) |
| A character outside the encoding | `&#x201C;` | `&#8220;` | the spelling of a character reference is the serializer's choice (Serialization 2.0 §5) |
| `generate-id()` values | `ID0EZB` | `d1n108` | unique but otherwise implementation-dependent (XSLT 2.0 §16.4.1); values are renamed by first occurrence |
| Whitespace between tags (`schematron-compile` only) | indents the first child of the root | none | the output of `indent="yes"`; the whitespace is the serializer's choice |

## Cases tried and not kept

* DocBook `manpages/docbook.xsl`: the reference stops with "you must use an XSLT engine that supports the evaluate() XSLT
  extension function", so there is nothing to compare with.
* DocBook `xhtml/docbook.xsl` is the HTML stylesheet with XML output; it adds 1.3 MB and the same code paths.
* DITA Open Toolkit and TEI stylesheets are XSLT 2.0, which `XslCompiledTransform` cannot run.

## Differences this corpus found in the engine

Building the corpus showed three things that a conformance test had not (all fixed in P5-09):

* `xsl:copy` did not copy the namespaces in scope on the element (XSLT 2.0 §11.9.1, `copy-namespaces`).
* An element or attribute built by `xsl:element`, `xsl:attribute` or a literal result element had no namespace node for the
  namespace of its own name, so `namespace::*` and `in-scope-prefixes()` missed it (namespace fixup, §5.7.3).
* The external entities of a stylesheet could not be read at all.
