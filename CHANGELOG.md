# Changelog

All notable changes are recorded here. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versioning: see docs/decisions.md D4.

## [Unreleased]

### Added
- IDE: XSD validation of XML documents (schema named by `xsi:schemaLocation` or chosen with XML > Assign Schema, F8 to validate); problems appear live (`docs/ide-design.md`).
- IDE: the schema chosen with XML > Assign Schema is remembered per file between runs.
- IDE: the XML tree remembers what was open and selected in each document when you switch tabs and back.
- IDE: a Text | Grid switch on XML documents shows repeating elements as a table (`docs/ide-design.md`).
- IDE: grid cells can be edited (values, and filling gaps); each edit changes only that spot in the text and is one undo step.
- IDE: HTML and XHTML results can be previewed as a web page (Source | Preview); the preview is locked down: no scripts, no navigation, no outside requests. Adds the `Microsoft.Web.WebView2` package.
- IDE: grid row operations: add, duplicate, delete and move rows (targeted text changes, one undo step each).
- `XsltTransformer.TraceListener` (`IXsltTraceListener`, `XsltTraceFrame`): a listener told when each template and function body starts and ends, for profilers.
- `XsltCompilerOptions.EnableDebugging` and `XsltTransformer.Debugger` (`IXsltDebugger`, `XsltDebugState`): a hook asked before each instruction, for debuggers.
- `XsltDebugState.Evaluate` and `EvaluateBoolean`: evaluate an XPath expression at a paused step (watches and breakpoint conditions).
- IDE: a Profile option and tab show calls, total and self time per template and function of a run.
- IDE: a debugger: breakpoints in the stylesheet, step into/over/out, call stack, variables and context item (Debug menu and tab; F6, F9, F10, F11).
- IDE: conditional breakpoints (an XPath condition per breakpoint, edited in a Breakpoints list on the Debug tab) and watch expressions evaluated at each pause.
- IDE: breakpoints follow edits to the stylesheet: they move with their lines, and one on a deleted line is removed.
- IDE: the Source / Preview choice for HTML results is remembered, between runs and between sessions.
- IDE: Ctrl+F5 runs once with the profiler on and shows the Profile tab.
- IDE: the HTML preview loads relative images, style sheets and fonts from the stylesheet's and the source's folders (Local files option, on by default); nothing else is read and no network address is allowed.
- IDE: breakpoints are remembered between runs, per file, as long as the file is unchanged.
- IDE: settings that persist between runs, reload prompts for files changed elsewhere, drag-and-drop and command-line opening, Ctrl+Tab between documents, an error log for unexpected exceptions (`docs/ide-design.md`).
- `XsltTransformer.Transform(XmlReader?, TextWriter, CancellationToken)`: a cancellable run.
- Repository scaffold: solution, projects, build configuration, CI, design docs.
- Public standalone XPath API: `XPathExpression.Compile` / `Evaluate` / `LoadDocument`, `XPathEvaluatorOptions`, `XPathResult`, `XPathResultItem`
  (`docs/interfaces.md`, "XPath evaluation API"). Results can carry the line and column of nodes in the source text.

## [1.0.0-rc.1] - 2026-12-02

Release candidate for 1.0.0 (gate G5). Not published to NuGet; the stabilisation period (4 weeks) starts here.

### Added
- XSLT 2.0 and XPath 2.0 engine: `XTransform.Xdm`, `XTransform.XPath`, `XTransform.Serialization`, `XTransform.Xslt` and the public
  API in `XTransform` (`XsltCompiler`, `XsltTransformer`).
- `XTransform.Compat`: a drop-in `XslCompiledTransform` (see `docs/migration-guide.md`).
- `XTransform.Cli`: the `xtransform` dotnet tool (`docs/cli.md`).
- User guide, migration guide and compat-differences; every C# sample in them is compiled and run by a test.
- Reviewed public API: `PublicAPI.Shipped.txt` is complete for all four libraries.

### Changed
- QT3 conformance: 14,730 of 15,326 (96.11%); the pass-rate floor is 92%. XSLT: 7,178 of 7,461 (96.21%); the floor is 95%.
- Casting NaN or INF to `xs:integer` or `xs:decimal` raises `FOCA0002` (was `FORG0001`).
- `fn:resolve-uri` returns an absolute relative argument without needing a base URI.
- `fn:codepoints-to-string` rejects characters that are not XML 1.0 `Char` (`FOCH0001`).
- A sequence held in memory is limited to 16,777,216 items (`XPDY0130`); see `docs/implementation-defined.md`.
- `system-property('xsl:product-version')` is `1.0.0`.

## [Unreleased]

### Fixed
- `schema-element(name)` and `schema-attribute(name)` in an XPath expression are `XPST0008` (the processor is not schema-aware, so no declaration is in scope); they raised `XPDY0002` when evaluated.
- QT3 harness: a source with role `$name` is bound to the variable `$name`; 86 known failures pass (QT3 96.11%).
- Duration arithmetic at the limits: a duration times an infinite or huge double is `FODT0002`; a duration divided by an infinite or huge double is zero; a quotient of two durations beyond `xs:decimal` is `FOAR0002`. These escaped as `OverflowException`.
- `idiv` with a non-numeric operand is `XPTY0004` (it escaped as `InvalidCastException`). QT3 is 14,745 of 15,326.
- Casting the empty string to `xs:NMTOKEN`, `xs:Name`, `xs:NCName`, `xs:ID`, `xs:IDREF` or `xs:ENTITY` raises `FORG0001` (it escaped as an `ArgumentException`); QT3 is 14,745 of 15,326.
- `cast as` and `castable as` to `xs:NOTATION` or `xs:anyAtomicType` are the static error `XPST0080`.
- Casts the specification does not allow are `XPTY0004`: `xs:gYearMonth` to `xs:gYear` or `xs:gMonth`, and `xs:gMonthDay` to `xs:gDay` or `xs:gMonth` (they succeeded).
- Lexical forms that are not valid are refused: `xs:double` / `xs:float` other than the XSD forms (`nan`, `Infinity`); `xs:anyURI` with a bad percent-escape or a leading colon; `xs:base64Binary` with non-zero unused bits in the last character; a duration with a `T` and no time component (`P1DT`); `xs:dateTime` / `xs:time` with seconds of 60 or more. QT3 is 14,818 of 15,326 after these.
- `idiv` with a NaN operand, or an infinite dividend, is `FOAR0002` (a zero divisor stays `FOAR0001`).
- `a to b` accepts integers beyond `long` (`xs:integer` has no limit), and a general comparison of an integer with a range (`<`, `<=`, `>`, `>=`, `!=`, as well as `=`) is answered from the bounds without building the range. QT3 is 14,846 of 15,326.
- Duration `*` and `div` by a number (F&O section 10.5): `div` by zero is `FODT0002` and NaN is `FOCA0005`; a plain `xs:duration` is `XPTY0004`; months are rounded half toward positive infinity (`-60.5` is `-60`); a duration of more days than a `long` holds parses and prints.
- `-` between two `xs:dateTime`, `xs:date` or `xs:time` values uses each operand's timezone (the implicit timezone when it has none), and a difference beyond `xs:dayTimeDuration` is `FODT0001`; they ignored the timezone. An `xs:time` plus or minus a year-month duration is `XPTY0004`. QT3 is 14,890 of 15,326.
- `fn:max` and `fn:min`: a NaN among the values gives NaN (it was an error); derived integer types keep their own type (`xs:unsignedShort` stays one); an `xs:anyURI` among strings is promoted to `xs:string`. `fn:index-of` never finds NaN (NaN eq NaN is false) and its search argument is exactly one value (`XPTY0004` for the empty sequence). QT3 is 14,908 of 15,326.
- `fn:doc`, `fn:doc-available`, `fn:collection` and `fn:element-with-id` exist in the standalone XPath library. They read through an internal `IDocumentSource` that a host attaches to the run (the QT3 harness does; the public API does not, so there they report no document); in XSLT `doc` and `doc-available` still use the stylesheet's resource resolver. `fn:id`, `fn:idref` and `fn:element-with-id` take exactly one node as the second argument (`XPTY0004` for the empty sequence). QT3 is 15,011 of 15,326.
