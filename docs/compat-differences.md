# Differences from `XslCompiledTransform` (XSLT 1.0 parity corpus)

XTransform implements XSLT 2.0. A stylesheet with `version="1.0"` runs in XSLT 2.0
*backwards-compatible mode* (XSLT 2.0 §3.8, XPath 2.0 §3.1.5), which reproduces most XSLT 1.0
behaviour but not all of it. This page lists every difference the parity corpus found against
the .NET Framework `System.Xml.Xsl.XslCompiledTransform`, with the reason, and says what to do
about it in a stylesheet.

The corpus is `tests/XTransform.Tests/Stylesheets/Xslt10Parity/` (decisions.md D6). Each folder
holds `style.xsl`, `input.xml` and `expected.out`, the reference output. Run it with
`eng/check-parity.sh`. Reference outputs are regenerated on Windows with
`powershell -File eng/generate-parity-expected.ps1` (Windows PowerShell 5.1, which loads the .NET
Framework implementation) or by the `RegenerateParity` test on net462.

The corpus holds 51 cases. 39 give the reference output byte for byte. The other 12 are listed
below; for each, `actual.out` in the case folder pins the output XTransform gives, so the test
fails if the difference changes. Differences 11 to 13 are not in the corpus because the
stylesheet or expression is an error in XSLT 2.0.

> **Status of `XTransform.Compat`.** The drop-in `XslCompiledTransform` replacement in
> `src/XTransform.Compat` exists (P5-02). The corpus runs through both `XsltCompiler` /
> `XsltTransformer` and `XTransform.Compat.XslCompiledTransform` (P5-03), with the same
> results; the differences below are those of the engine, so they apply to both. The
> differences that belong to the Compat API itself are in the last section.

## Differences, by cause

### Numbers (XPath 2.0 is more exact than XPath 1.0)

In backwards-compatible mode an arithmetic operand is converted to `xs:double`
(XPath 2.0 §3.4), so the result is a double, and a double is written as a string by the XPath 2.0
rules (F&O §17.1.2), not the XPath 1.0 rules.

| # | Case | XSLT 1.0 | XTransform | What to do |
| --- | --- | --- | --- | --- |
| 1 | `double-to-string-form` | `1000000 * 2` is `2000000`; `1 div 0` is `Infinity`; `-0` and `round(-0.4)` are `0`; `1000000 * 1000000 * 1000000` is `1000000000000000000` | `2.0E6`, `INF`, `-INF`, `-0`, `1.0E18` | A double of 1e6 or more (or under 1e-6) is written in scientific notation. Write totals with `format-number()`. `123456789.123456789` (a decimal literal) keeps all its digits, where XSLT 1.0 rounded it to a double (`123456789.12345679`) |
| 2 | `number-string-parsing` | `number('1e3')` and `number('+5')` are `NaN`; `number('-0')` is `0` | `1000`, `5`, `-0` | XPath 2.0 reads the XML Schema double lexical form: an exponent and a leading `+` are allowed, and negative zero exists |
| 3 | `format-number-rounding` | `format-number(2.5,'0')` is `3`, `0.05` with `0.0` is `0.1` | `2` and `0.0`: ties round to even (XSLT 2.0 §16.4.2) | Round first with `round()` if you need half-up |
| 4 | `system-property-version` | `system-property('xsl:version')` is `1` | `2.0` | Test `system-property('xsl:version') >= 2` rather than `= 1` |

### Content construction

| # | Case | XSLT 1.0 | XTransform | What to do |
| --- | --- | --- | --- | --- |
| 5 | `adjacent-atomic-values` | `<xsl:copy-of select="'text'"/><xsl:copy-of select="1 + 1"/>` gives `text2` | `text 2`: adjacent atomic values in a sequence constructor are separated by a space (XSLT 2.0 §5.7.1). `xsl:value-of` instructions are not affected (`ab`) | Use `xsl:value-of` or `xsl:text` for each piece of text |

### Output order and serialization

| # | Case | XSLT 1.0 | XTransform | What to do |
| --- | --- | --- | --- | --- |
| 6 | `element-attribute-sets` | attributes from an attribute set come out in the order `data-x`, `class` | `class`, `data-x`: the order of the attribute set is kept. Attribute order is not significant (XDM) | None; compare with an XML-aware tool |
| 7 | `namespaces-literal-result`, `namespace-alias-and-exclude` | namespace declarations are written in the order `z`, `a`, `b` (and after the attributes `skip:a`) | the order they were declared, before the attributes | None; compare with an XML-aware tool |
| 8 | `output-html`, `html-output-detection` | `method="html"` indents by default, writes `<META http-equiv="Content-Type" content="text/html; charset=utf-8">` and a lower-case `<!DOCTYPE html PUBLIC ...>` | no indentation (the default of `indent` is `no` in XSLT 2.0), `<meta http-equiv="Content-Type" content="text/html; charset=UTF-8">` and `<!DOCTYPE HTML PUBLIC ...>` | Add `indent="yes"` if you want indentation |
| 9 | `output-xml-declaration` | the declaration says `encoding="utf-8"` | `encoding="UTF-8"`, as written in `xsl:output`. The reference output is written with a BOM-less `UTF8Encoding` object (so the corpus is byte-comparable), and the .NET writer names it from that object | None |

### Sorting

| # | Case | XSLT 1.0 | XTransform | What to do |
| --- | --- | --- | --- | --- |
| 10 | `sort-case-and-accents` | `xsl:sort` with no `lang` or `collation` orders by the current culture: `alpha`, `Beta`, `Écrit`, `Gamma & Delta` | Unicode code point order: `Beta`, `Gamma & Delta`, `alpha`, `Écrit` (the default collation of XSLT 2.0 is the code point collation) | Set `lang` or `collation` on `xsl:sort`, or `default-collation` on the stylesheet, to get a culture-aware order |

### Not in the corpus (an XSLT 2.0 error where XSLT 1.0 had a value)

| # | Case | XSLT 1.0 | XTransform |
| --- | --- | --- | --- |
| 11 | `sum()` of nodes that are not numbers | `NaN` | `FORG0001` (the string is cast to `xs:double`, F&O §15.4.1) |
| 12 | `1 < 2 < 3` | allowed (left-associative) | static error: comparison operators do not chain in XPath 2.0 (§3.5) |
| 13 | `version="1.1"` with an unknown instruction | the instruction is ignored or its `xsl:fallback` runs (forwards-compatible processing) | static error: forwards-compatible mode starts above 2.0 (XSLT 2.0 §3.9), so `version="1.1"` is backwards-compatible mode, where an unknown `xsl:` element is an error |

### The `XTransform.Compat.XslCompiledTransform` API (P5-03)

Checked by running the same calls on `System.Xml.Xsl.XslCompiledTransform` (.NET Framework 4.x,
Windows PowerShell 5.1). Parameters (string, number, boolean, node-set), extension objects,
`msxsl:node-set()`, `OutputSettings`, a `documentResolver` given to `Transform`, input from an
`XPathDocument`, and `XsltSettings.TrustedXslt` on a stylesheet with no script behave the same.

| # | What | .NET Framework | XTransform.Compat | What to do |
| --- | --- | --- | --- | --- |
| 14 | An extension object with several overloads of one name and arity | the call fails (`XslTransformException`) whatever the arguments | the overload that suits the argument types best is called | Nothing; code that worked on the framework has one overload per name and arity |
| 15 | `document()` with no resolver | an `XmlUrlResolver`: files and the network | local files only; no network access | Pass your own `XmlResolver` to `Transform` if you need the network |
| 16 | `msxsl:script` | compiled when `XsltSettings.EnableScript` is true | `Load` throws `NotSupportedException` when `EnableScript` is true and the stylesheet has a script block; otherwise the block is ignored | Move the script into an extension object |
| 17 | Exception classes | `XslLoadException` from `Load`, `XslTransformException` from `Transform` | `XsltCompileException` and `XsltException`; the engine's exception (with its error code) is the inner exception | Catch `XsltException`, which all of them derive from |

## Behaviour that matched

The corpus checks, byte for byte: template matching, priorities and conflict resolution, modes,
`xsl:apply-imports`, `xsl:import` and `xsl:include`, built-in template rules, named templates
and parameters, variable scope (see below), result tree fragments, `xsl:key` and grouping,
`xsl:number`, `xsl:copy` and `xsl:copy-of`, `xsl:element` and `xsl:attribute`, comments and
processing instructions, `xsl:strip-space`, `xsl:message`, `document()`, `id()`, `current()`,
`generate-id()`, the string, number and boolean functions, comparison rules for node sets,
`xsl:output` with `method="text"` and `method="xml"` (declaration, `standalone`, `indent`,
`cdata-section-elements`, `disable-output-escaping`).

## Found and fixed by the corpus

- A template called with `xsl:call-template` (or a function) could see the local variables of the
  caller; a name that is also a global variable gave the wrong value. A template body now sees only
  the global variables and its own parameters (XSLT 2.0 §9.2, §10.3).
- On .NET Framework a double that needs 16 digits was written with 17 (`1 div 3` was
  `0.33333333333333331`), and `number('-0')` was positive zero.
