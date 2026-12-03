# Phase 5 — Stabilisation and the drop-in layer: task list (DRAFT)

> **Status: draft for Stephen to edit.** The gate (G5), the floors and the stabilisation period
> were decided in P5-01 and are in decisions.md D1. Task IDs, order and scope can still change.

Goal: take the G4 engine (7,123 of 7,461 XSLT tests, 95.5%; QT3 13,915 of 15,326, 90.8%;
`0.4.0-preview.1`) to a `1.0.0` that people can adopt: the drop-in `XslCompiledTransform`
replacement exists and is tested, the failures that remain are a short, explained list, the public
API is reviewed, and the packages and documentation are ready to publish.

Phase 5 adds no XSLT 3.0 or XPath 3.x behaviour and no schema-aware features (CLAUDE.md,
decisions.md D2).

## Proposed gate G5 (to be decided in P5-01)

| Gate | Proposed criteria |
| --- | --- |
| **G5 — 1.0 candidate** | 1. `XTransform.Compat.XslCompiledTransform` exists and the XSLT 1.0 parity corpus (D6) passes through it as well as through `XsltCompiler`. 2. XSLT conformance ≥ 95% of in-scope tests and QT3 ≥ 92%, or each remaining miss has a written reason. 3. No `public` member is unreviewed; `PublicAPI.Shipped.txt` is complete. 4. A migration guide and a user guide are published. 5. `1.0.0-rc.1` built; a stabilisation period (length decided in P5-01) passes with no new bug that changes output. |

The 95% and 92% figures are starting points. They are a floor for Stephen to set, not something
the task list can decide (CLAUDE.md: gate thresholds are asked about first).

## How to work through this list

Same rules as Phase 4:

- One task per branch named `p5-NN-short-name`; the checkbox is ticked in the same PR.
- A task that changes a conformance count re-runs both XSLT shards and QT3, states before and
  after numbers in the PR, regenerates `known-failures/xslt-g3.txt`
  (`eng/generate-xslt-known-failures.ps1`) and raises the baseline files in the same PR. Never
  lower a floor silently.
- Do not wrap the full suite in `timeout`; use the `XTRANSFORM_XSLT_SETS` /
  `XTRANSFORM_XSLT_SKIP_SETS` selectors. Never build while a conformance run is going. A QT3-only run sets
  `XTRANSFORM_SKIP_XSLT=1`: a `FullyQualifiedName~Qt3ConformanceTests` filter alone still runs the XSLT fixture (about 15 minutes).
- Ask before changing public API, adding packages, or changing pinned suites, filters or gate
  thresholds. Note implementation-defined choices in `implementation-defined.md`.
- Publishing to NuGet stays a separate, manual, confirmed step.

| ID | Task | Addresses | Depends on |
| --- | --- | --- | --- |
| P5-01 | Decide gate G5, the enforced floors and the stabilisation period | G4 floor still enforces only 0.40 | — |
| P5-02 | `XTransform.Compat.XslCompiledTransform` | the project has no types | P5-01 |
| P5-03 | Run the parity corpus through Compat; extend it | 12 documented differences, `msxsl:node-set` | P5-02 |
| P5-04 | Missing runtime and static checks | 34 `dynamic-error-not-raised` / `static-error-not-raised` | — |
| P5-05 | Spurious errors, wrong error codes, missing functions | 16 + 13 + 7 + 7 entries | — |
| P5-06 | XML 1.1 input and output | about 13 `xml-input` / `serialization` entries | — |
| P5-07 | Implementation limits: `xs:decimal` digits, `xsl:number` languages and tokens | 12 `implementation-limit` entries | — |
| P5-08 | Performance review of the nine timeouts; benchmark tracking | 9 `performance` entries | — |
| P5-09 | Real-world stylesheet corpus beyond the five (DocBook, DITA) | G3's five stylesheets only | — |
| P5-10 | CLI review (`xtransform` tool) | `src/XTransform.Cli` | — |
| P5-11 | Public API review; fill `PublicAPI.Shipped.txt` | every `public` member | P5-02 |
| P5-12 | Documentation: README, user guide, migration guide | — | P5-02, P5-11 |
| P5-13 | Gate G5 run, `1.0.0-rc.1`, stabilisation | — | all |

---

## P5-01 Decide gate G5, the floors and the stabilisation period

- [x] Done

**Result (branch `p5-01-gate-g5`; decided by Stephen).** G5 is recorded in decisions.md D1 as
proposed: 95% XSLT, 92% QT3 (or a written reason for each miss), Compat plus parity, reviewed public
API, guides, `1.0.0-rc.1` and a stabilisation period of **4 weeks** (ends after 2 weeks with no bug
that changes output). Enforced floors: XSLT combined **0.95** (measured 95.5%, 7,123 of 7,461) and
QT3 **0.90** (measured 90.8%, 13,915 of 15,326). The QT3 floor is below G5's 92% on purpose; raise
it in the task that lifts QT3 (P5-04, P5-05). Both baseline scripts pass against the P4-29
summaries; `.github/workflows/ci.yml` labels now say "pass-rate floor" instead of "gate G3".

**Scope.** Stephen decides; this task records it in decisions.md D1 and D4 and implements it in
the baseline files and CI.
1. The G5 criteria above (keep, change or drop each one).
2. The enforced floors. `xslt-baseline.json` still enforces the G3 minimum of 0.40 and only
   reports the distance to G4's 0.90; QT3's floor is 0.85. Raise them to the G4 and G5 figures
   so that a regression fails CI.
3. How long the stabilisation period is, and what ends it.

**Acceptance.** decisions.md says what G5 is; `eng/check-xslt-baseline.sh` and
`eng/check-conformance-baseline.sh` enforce the decided floors; CI is green with them.

## P5-02 `XTransform.Compat.XslCompiledTransform`

- [x] Done

**Scope.** The drop-in replacement described in design.md ("Backwards-compatible mode", API
level). `src/XTransform.Compat` has a project and empty `PublicAPI` files but no types. Members:
`Load` (URI, `XmlReader`, `IXPathNavigable`, with `XsltSettings` and `XmlResolver`),
`Transform` (to `Stream`, `TextWriter`, `XmlWriter`; from URI, `XmlReader`, `IXPathNavigable`),
`OutputSettings`, `XsltArgumentList` parameters and extension objects, `XsltSettings`
(`EnableDocumentFunction`, `EnableScript` is rejected). `msxsl:node-set()` as an alias of the
XSLT 2.0 behaviour; `msxsl:script` is a documented gap.

Open points to ask first: this is new public API (interfaces.md must list the signatures
before any code), and the net462 and netstandard2.0 `System.Xml.Xsl` types must not be
referenced (names collide). Write the signatures into interfaces.md in the same PR.

**Acceptance.** Every member above compiles against the same call sites as
`System.Xml.Xsl.XslCompiledTransform` (a test file whose only change is the `using` line);
unit tests on net8.0 and net462; entries in `PublicAPI.Unshipped.txt`.

**Result (branch `p5-02-compat-xslcompiledtransform`).** `XTransform.Compat.XslCompiledTransform` has the 2 constructors, `OutputSettings`, 6 `Load` and 16 `Transform` overloads listed in interfaces.md ("Compat API"; P5-03 removed four that the framework does not have); `XsltArgumentList` and `XsltSettings` are the framework's own types (decided by Stephen). Extension objects are bound by reflection (public instance methods, overloads chosen by argument type); `msxsl:node-set()` and `exsl:node-set()` return their argument; `EnableScript` throws `NotSupportedException`; `EnableDocumentFunction` false makes `document()` raise FOER0000 through the new `XsltCompilerOptions.AllowDocumentFunction` (default true; the only change to the `XTransform` package API). Errors are thrown as `XsltCompileException` (from `Load`) and `XsltException` (from `Transform`) with the engine's exception inside. Two things differ from what the task text assumed. A file that imports both `System.Xml.Xsl` and `XTransform.Compat` sees two `XslCompiledTransform` types, so a migration is a `using` change plus `using XslCompiledTransform = XTransform.Compat.XslCompiledTransform;` where `System.Xml.Xsl` is still needed. An extension function that no object supplies fails when the call runs (XPST0017), not at `Load`. An engine bug found on the way: a node that an extension function returns, or that is passed as a parameter, was built with another name pool, and a run keeps every tree in one pool, so its element names came out wrong (`<w>` as `<r>`); `ForeignNodeImporter` now copies such nodes into the run's pool. Unit tests: 29 new (27 Compat, 2 for the option); net8.0 5,738 passed, net462 5,737. Core XSLT shard 5,794 of 6,001 and QT3 13,915 (both unchanged), real-world 5/5, parity 51/51 on both frameworks. Not done here: running the parity corpus through Compat (P5-03); `msxsl:script`; `XsltArgumentList` entries are only read for the stylesheet's declared parameters and the namespaces it declares.

## P5-03 Run the parity corpus through Compat; extend it

- [x] Done

**Scope.** `Xslt10ParityTests` uses `XsltCompiler` / `XsltTransformer`. Run the same 51 cases
through `Compat.XslCompiledTransform`, and add cases the compiler path cannot reach: stylesheet
parameters through `XsltArgumentList`, extension objects, `xsl:output` overridden by
`OutputSettings`, `msxsl:node-set`, a custom `XmlResolver`, `document()` with
`EnableDocumentFunction`. Regenerate references with `eng/generate-parity-expected.ps1`.
Revisit the 12 documented differences in `docs/compat-differences.md`: any that a Compat option
can reasonably hide (for example the `indent` default of `method="html"`) is a decision for
Stephen, recorded in `implementation-defined.md`.

**Acceptance.** The corpus passes through both paths on net8.0 and net462; every difference is in
`docs/compat-differences.md`.

**Result (branch `p5-03-parity-through-compat`, stacked on P5-02).** All 51 corpus cases give the same bytes through `XTransform.Compat.XslCompiledTransform` as through `XsltCompiler` (39 match the reference, 12 are the documented differences), on net8.0 and net462: 102 parity tests. The Compat-only cases were not added to the corpus folders, because `eng/generate-parity-expected.ps1` runs a stylesheet and an input with no arguments, extension objects or resolvers. Instead the same calls were run on `System.Xml.Xsl.XslCompiledTransform` (.NET Framework 4.x, Windows PowerShell 5.1) and the results written into 20 unit tests, marked as such. That check found four things Compat had wrong, all fixed here: a UTF-8 `Stream` result starts with a byte order mark; `XsltSettings.EnableScript` only matters when the stylesheet has a `msxsl:script` block (`TrustedXslt` on an ordinary stylesheet loads); with no resolver `document()` reads files (it does not find nothing); and the framework has no `Stream` or `TextWriter` form of `Transform` that takes a `documentResolver`, so the four I had added are gone. `docs/compat-differences.md` gains 4 differences (14 to 17 in a new section: overload ambiguity, no network for `document()`, no `msxsl:script`, exception class names). Not changed: the 12 engine differences stay as they are. Whether Compat should hide any of them (for example the `indent` default of `method="html"`, or the sort collation) is a decision for Stephen and would be an option on `XslCompiledTransform` (public API), so it is not done here.

## P5-04 Missing runtime and static checks

- [x] Done

**Scope.** The 34 known failures where the test expects an error and the transformation
succeeds: 24 `dynamic-error-not-raised` (9 in `error`, plus `type`, `sequence`, `namespace`,
`extension-functions`, `expression`, `number`, `initial-mode`, `strip-space`, `xml-version`) and
10 `static-error-not-raised` (7 in `function`: XTSE0080, XTSE0090, XTSE0020, XPST0017). One check
each; group by the place the check belongs (declaration collector, type check, runtime).

**Acceptance.** Each fixed test leaves the list; before/after numbers in the PR; no regression in
the core shard or QT3.

**Result (branch `p5-04-missing-checks`).** 27 of the 34 now pass, and two `output-mismatch` tests (`sequence-0113`, `sequence-0125`) with them: **core 5,794 → 5,823 of 6,001**, known failures 323 → 294, no regression; `unicode-90` unchanged at 1,329; QT3 unchanged at 13,915 (0 failed); the whole run 7,152 of 7,461 (95.9%). Unit tests: 31 new; net8.0 5,739 passed, net462 5,738. Parity 51/51 and real-world 5/5 on both frameworks.
What was done, by cause:
- **Nodes with no document above them (6 + 2 tests).** An element, comment, text or processing instruction built in a sequence constructor (a variable with `as="element()"`, a function result) was held in a document node, so it had a parent and `/` worked. It is now parentless: `TinyTree.HasImplicitDocument` marks such a tree, `GetParent` answers -1 for its item, `/` raises XPDY0050, `key()` and `unparsed-entity-uri()` and `unparsed-entity-public-id()` raise XTDE1270, XTDE1370 and XTDE1380, and a rooted pattern does not match.
- **Invocation:** both an initial mode and an initial template is XTDE0047; an initial mode named only by `mode="#all"` rules is XTDE0045.
- **Declarations:** a function named in the XSLT, XML Schema, XPath functions or schema-instance namespace is XTSE0080; `required` or `tunnel` on a function parameter is XTSE0090; an `override` that is not yes or no is XTSE0020; `xsl:value-of` with neither `select` nor content is XTSE0870.
- **Run time:** an `xsl:element` or `xsl:attribute` in the XMLNS namespace or with the prefix `xmlns` is XTDE0835 or XTDE0865; an `xsl:number` `lang` that is not a language is XTDE0030; an attribute in the body of `xsl:copy` of a document node is XTDE0420.
- **XPath:** `node-name()` and `nilled()` with no argument are XPST0017 (they are 3.0 forms; four unit tests changed to pass `.`); `lt`, `gt`, `le` and `ge` on `xs:gYear`, `xs:gYearMonth`, `xs:gMonthDay`, `xs:gDay` and `xs:gMonth` are XPTY0004; an unprefixed type name uses the default element/type namespace, so `instance of string` is XPST0051 unless `xpath-default-namespace` says otherwise, and `use-when` now sees the `xpath-default-namespace` in scope on its element; `function-available()` in `use-when` raises XTDE1400 for a name that is not a QName with a bound prefix.
- **A bug found on the way:** a path step such as `//item/(if (position() = 3) then … else …)` always saw position 1 and size 1; it now sees its position among the input items (`last()` too), which also lets the mixed nodes-and-atoms error XPTY0018 fire.
- Public API: three error-code constants in `XsltErrors` (XTDE0047, XTDE0835, XTDE0865), listed in `PublicAPI.Unshipped.txt`.

Seven stay, each with its cause in `eng/known-failure-causes.txt`: `error-0640d` and `error-0640f` (circularity through a pattern or key variable is not detected), `error-FODC0002a` (an unreadable `document()` resource recovers with an empty result), `strip-space-023` (harness: it gives the document node as context where the test expects none), `type-0168a` (`xs:QName()` on a non-literal string is not rejected), `xml-version-029` and `xml-version-030` (XML 1.1 name and character checks on XML 1.0 output, P5-06).

## P5-05 Spurious errors, wrong error codes, missing functions

- [x] Done

**Scope.** Entries where the engine raises an error it should not, or the wrong one:
`spurious-static-error` (16; `use-when` removing the root element, non-ASCII names, AVT
braces), `spurious-dynamic-error` (13), `wrong-error-code` (7) and `missing-function` (7:
`collection()` and `doc-available` under `use-when`; `exsl:node-set` is the same alias as
`msxsl:node-set` in P5-02). Decide whether `collection()` is implemented through the resource
resolver (implementation-defined, note it).

**Acceptance.** As P5-04. Entries that stay have a reason.

**Result (branch `p5-05-spurious-errors`).** 12 of the 43 entries now pass: **core 5,823 → 5,835 of 6,001**, known failures 294 → 282, no regression; `unicode-90` unchanged at 1,329; QT3 unchanged at 13,915 (0 failed); the whole run 7,164 of 7,461 (96.0%). Unit tests: 17 new; net8.0 5,855 passed, net462 5,854. Parity 101/101 (both paths) and real-world 5/5 on both frameworks. By cause:
- **Reading a stylesheet:** an attribute value template skips XPath comments, so braces and quotes inside `(: … :)` no longer end it (`avt-1202`); the attributes of a top-level element from another namespace are data, not templates (`avt-1502`); `xml:space="preserve"` no longer turns white space into content inside `xsl:analyze-string`, `xsl:attribute-set` (and the other element-only XSLT elements), or before the `xsl:param`s that start a template or function (`whitespace-001`, `-006`, `-014`).
- **XPath:** a predicate that yields several nodes is true instead of an error (`select-2006`, `sort-052`, `sort-053`); a name after a multiplication star is a name test (`' 6 ' * div`, `select-3401`); `resolve-uri('g:h', base)` returns a reference that has a scheme as it is (`base-uri-006`).
- **`xsl:comment`:** a `--` or a final `-` gets a space after the hyphen instead of raising XTDE0450 (XSLT 2.0 §11.4; two old unit tests that expected the error now expect the spaces; `construct-node-007`, `-017`).
- **Added:** `exsl:node-set()` in every stylesheet (EXSLT; listed in `implementation-defined.md`); the same alias `XTransform.Compat` already had for `msxsl:node-set()`.
The 31 that stay have their reason in `eng/known-failure-causes.txt`: 5 `collection()` (needs a collection resolver in the public API; **a decision for Stephen**), 5 `use-when` on the root of an included or embedded module (XSLT 2.0 §3.12 for module roots still to work through), 4 XSLT 3.0 behaviour (re-classified `out-of-scope`: `||` twice, `xsl:sequence` content, `XTSE0010` for an unknown instruction under forwards-compatible processing), 3 XML 1.1 names (P5-06), 1 decimal literal of more than 28 digits (P5-07), 1 DocBook chunker that needs an extension for several result documents, and 12 single causes (global parameter typing, a 3.0 `xsl:mode` stylesheet, `doc()` and `doc-available()` in `use-when`, `math:constant`, entity references, and the like) listed one by one.

## P5-06 XML 1.1 input and output

- [x] Done

**Scope.** About 13 entries: stylesheets and sources that use XML 1.1 names or namespace
undeclarations (`xml-input`, 7) and output that must write `xmlns:n=""` and the `<b/>` form
(`serialization`, 6). Needs a reader that accepts XML 1.1 and a serializer that writes
namespace undeclarations when `version="1.1"`. Check what `System.Xml` offers on net462,
net8.0 and netstandard2.0 first; if none can read XML 1.1, decide with Stephen whether this is
out of scope for v1 and say so in decisions.md.

**Acceptance.** The entries pass, or the decision to leave them is recorded with the reason.

**Result (branch `p5-06-xml11`; decided by Stephen).** `System.Xml` cannot do full XML 1.1 on any target (it rejects `xmlns:p=""`, name characters beyond the XML 1.0 Fourth Edition tables in the reader and the writer, and the engine reads no external DTD subset by design), so **full XML 1.1 is out of scope for v1**; decisions.md D2 and implementation-defined.md say what works and what does not. Added: XML 1.0 output that holds a character XML 1.0 forbids (a control character from an XML 1.1 document) raises **SERE0006** in text, attributes, comments and processing instructions (`XsltErrors.SERE0006`, a new public constant in `PublicAPI.Unshipped.txt`; 5 unit tests). The 23 entries (6 `namespace`, 12 `xml-version`, 5 entity) are reclassified `out-of-scope` with a reason each; no test passes that did not before: core 5,835 of 6,001, `unicode-90` 1,329, QT3 13,915 (0 failed), parity 101/101, real-world 5/5, unit tests net8.0 5,860 and net462 5,859. I tried writing `xmlns:p=""` through a filter on the writer and reverted it: an `xsl:element` child must inherit its parent's namespace nodes, which no receiver records (`inherit-namespaces` is validated but not modelled), so the output would have had wrong undeclarations.

## P5-07 Implementation limits

- [x] Done

**Scope.** `xs:decimal` is limited to the 28 digits of `System.Decimal` (3 `math` entries;
design choice: a `BigInteger`-backed decimal, or keep the limit and document it, which also
affects `xs:integer` division and `format-number`); `xsl:number` words in English only (6) and
`format` tokens beyond `1 a A i I` and the digit families (2); one XSLT 3.0 stylesheet that is
out of scope.

**Acceptance.** Each is fixed or has an explicit entry in `implementation-defined.md`.

**Result (branch `p5-07-limits`; decided by Stephen: a BigInteger-backed decimal).** `xs:decimal` has as many digits as the value needs. `XsdDecimal` keeps a value that `System.Decimal` holds exactly as a `decimal` (the common case) and any other value as an integer and a scale; the public members are unchanged, except that `XsdDecimal.Value` throws `OverflowException` for a value of more than 28 digits. Exact for any size: literals, casts (string, integer, float and double), `+ - *`, `idiv`, `mod`, unary minus, `abs`, `floor`, `ceiling`, `round`, `round-half-to-even`, comparison, grouping keys and `distinct-values`. `div` keeps every digit of a quotient that ends and 28 significant digits (rounded half up, as before) for one that does not. Fixed: `format-number-047`, `math-3311`, `-3313`, `-3315` (**core 5,835 → 5,839 of 6,001**, whole run 7,168 of 7,461; `unicode-90` 1,329, QT3 13,915 with 0 failed, parity 101/101, real-world 5/5, unit tests net8.0 5,892 and net462 5,891, 32 of them new). Duration and date-time seconds still use `decimal`. `xsl:number` in languages other than English, and number format tokens beyond `1 a A i I` and the digit families, stay: `implementation-defined.md` already records both (the 8 `number` entries are German and Greek numbering that the suite takes from Saxon's optional numberers). The one XSLT 3.0 stylesheet (`variable-4802`) stays out of scope.

## P5-08 Performance review

- [x] Done

**Result (branch `p5-08-performance`).** The nine timeouts are fixed or explained: eight `unicode-90` tests pass in 1 to 2
seconds (stale entries) and `normalize-unicode-008` went from 47 s to 0.8 s once a comparison with a range stopped building
the range. The review also found a process-ending stack overflow on deep `xsl:function` recursion (now `XTDE0810`) and a
2.7x slowdown of decimal division after P5-07 (recorded, not changed). Five scenarios are tracked in
`bench/XTransform.Benchmarks/TrackedScenarios.cs` with a baseline in `bench/baseline.json`, a 3x regression check and a CI
job that does not gate. The record, machine and date are in [benchmarks.md](benchmarks.md).
Now: `unicode-90` 1,337 of 1,460, combined 7,177 of 7,461.

**Scope.** Eight `unicode-90` C and Cn tests and `normalize-unicode-008` time out. Find out
whether they are slow because of an algorithm (regex over a large input, normalization) or
because of the harness limit. Add the `bench/` cases to CI as a tracked baseline (a
regression threshold, not a gate) and add a deep-recursion scenario.

**Acceptance.** The nine tests pass or have a measured reason; a benchmark run is recorded in
`docs/` with the machine and date.

## P5-09 Real-world stylesheet corpus

- [x] Done


**Result (branch `p5-09-realworld`; sources chosen by Stephen: public upstream XSLT).** Eleven cases now: the five
from G3 plus six new ones: DocBook XSL 1.79.2 (`html` and `fo`, 40 modules each, MIT) and the four stages of ISO
Schematron (include, abstract expand, compile to a validator, and the generated validator run on a document; MIT). All
pass on net8.0 and net462. The five old cases and the three byte-identical-after-encoding-name Schematron cases are
compared as bytes or with the encoding name and line breaks folded; the DocBook and `schematron-compile` cases need
the documented normalisation (attribute order, character references, `generate-id()` values, indentation), each with its
reason in `tests/XTransform.Tests/Stylesheets/RealWorld/README.md`. DocBook's `manpages` stylesheet cannot run on the
reference and is not kept. The corpus found three engine gaps, fixed here: `xsl:copy` now copies the namespaces in scope
(`copy-namespaces="no"` honoured; fixes `namespace-2101`), a constructed element or attribute gets a namespace node for its
own name (namespace fixup, §5.7.3), and a stylesheet's external entities can be read with the new
`XsltCompilerOptions.AllowExternalEntities` (default false; chosen by Stephen; source documents never read them).
Now: core 5,841 of 6,001, `unicode-90` 1,337 of 1,460, combined 7,178 of 7,461. QT3 unchanged (13,915).
**Scope.** G3 checks five stylesheets byte for byte. Add more from real use (DocBook, DITA, and
Stephen's own integration stylesheets) in the differential layer of design.md's testing table:
each is run on a reference processor and compared. The two failing `docbook` tests are the
starting point.

**Acceptance.** At least ten stylesheets in `tests/XTransform.Tests/Stylesheets/RealWorld/`
(Stephen chooses them, as for G3), each byte-identical or explained.

## P5-10 CLI review

- [x] Done

**Result (branch `p5-10-cli`).** The tool was a stub that printed "the engine is not implemented yet"; it now compiles
the stylesheet, runs it and reports as `docs/cli.md` says. Options: `-xsl`, `-s` (`-s:-` is standard input), `-o`, `-it`,
`-im` (local name or `{uri}local`), `name=value` parameters (untyped, so the declared type converts them; an undeclared
name is a usage error), `-ee` (`AllowExternalEntities`), `-wx`, `-quiet`, `--help`, `--version`. Exit codes: 0 success,
1 static or dynamic error or a document that is not well-formed, 2 wrong command line, 3 a file that cannot be read or
written. The principal result is held in memory and written only on success, so a failed run leaves no partial file.
`xsl:result-document` writes files next to the `-o` file. Errors are `file(line,col): error CODE: message` on stderr.
Thirty-five tests in the new project `tests/XTransform.Cli.Tests` (chosen by Stephen) start the built tool as a process
on net8.0. No public API changed.

**Scope.** `src/XTransform.Cli` is the `xtransform` dotnet tool. Review it against what a user
needs: stylesheet and source arguments, `-param`, `-o`, `-it` / `-im`, exit codes that follow
the error model (decisions.md D3), `--version`, messages written to stderr. Add tests that run
it as a process.

**Acceptance.** Documented commands behave as documented; tests run on net8.0.

## P5-11 Public API review

- [x] Done

**Result (branch `p5-11-public-api`; the two removals were decided by Stephen).** 570 public members in four packages:
`XTransform` 60 (7 types), `XTransform.Compat` 25 (1), `XTransform.Xslt` 24 (2: `IResourceResolver`,
`XsltOutputSettings`), `XTransform.Xdm` 461 (24). `XTransform.XPath`, `XTransform.Serialization` and `XTransform.Cli`
have none. Every public member has an XML doc comment (CS1591 is an error). Two members that no package uses became
`internal`: `IXdmIterator` with `XdmSequence.GetIterator()` (consumers enumerate with `IEnumerable<XdmItem>`) and the
constructor of `Diagnostic` (only the engine creates one); `interfaces.md` says so. All four `PublicAPI.Unshipped.txt`
are now empty and their entries are in `PublicAPI.Shipped.txt`; from here, removing or changing a member is a breaking
change (D4). **Gap, not changed:** there is no public way to build an `XdmNode` (from an `XmlReader`, say), so a host can
pass atomic values as parameters but not a document; add one in 1.x if hosts ask (adding is not breaking).

**Scope.** List every `public` member in all packages, remove or `internal`-ise what does not
belong, check XML doc comments, and move `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt`.
After this, removing a member is a breaking change (decisions.md D4). Stephen approves the list.

**Acceptance.** `PublicAPI.Unshipped.txt` is empty in every project; the build has no
RS0016 / RS0017 warnings; the list is in the PR description.

## P5-12 Documentation

- [x] Done

**Result (branch `p5-12-docs`).** The README now says where the project stands (96.2% XSLT, 90.8% QT3, not on NuGet
yet), shows a five-line example and links every page. New: `docs/user-guide.md` (compile, transform, parameters, initial
template and mode, extension functions, output, result documents and messages, resolver and security options, errors and
warnings, known limits) and `docs/migration-guide.md` (steps, what is the same, API differences, engine differences,
built from `compat-differences.md`). `implementation-defined.md` links to both. **Every C# block in the three documents is
a sample in `tests/XTransform.Tests/Docs/DocSamples.cs`**: `DocSamplesTests` runs each one (net8.0 and net462) and fails if
a document shows code that differs from its sample, if a C# block has no sample, or if a sample is shown nowhere. To
change a sample, edit `DocSamples.cs` and the document together. The guide says what the engine cannot do yet (no
public way to build an `XdmNode`, no `collection()` hook); NuGet install instructions wait for publication (P5-13).

**Scope.** README (what it is, install, five-line example), a user guide (compile, transform,
parameters, extension functions, output, errors), a migration guide from
`XslCompiledTransform` based on `docs/compat-differences.md`, and a page of
implementation-defined behaviour linked from `docs/implementation-defined.md`.

**Acceptance.** Every code sample in the docs is compiled by a test.

## P5-13 Gate G5 run, `1.0.0-rc.1`, stabilisation

- [ ] Done (gate run, baselines and `1.0.0-rc.1` packages are done, see docs/g5-report.md; the 4-week stabilisation is still to run)

**Scope.** Run both XSLT shards and QT3, the parity corpus through both paths, the real-world
stylesheets and the unit tests on net8.0 and net462. Bump `Directory.Build.props` to
`1.0.0-rc.1`, build the packages, record the baselines. Publishing to NuGet is a separate manual
step. Then run the stabilisation period decided in P5-01 and fix what it finds.

**Acceptance.** G5 as decided in P5-01; `artifacts/conformance/xslt-summary.md` figures in the
PR; `1.0.0` is not published until Stephen says so.
