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
  `XTRANSFORM_XSLT_SKIP_SETS` selectors. Never build while a conformance run is going.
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

- [ ] Done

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

## P5-03 Run the parity corpus through Compat; extend it

- [ ] Done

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

- [ ] Done

**Scope.** Entries where the engine raises an error it should not, or the wrong one:
`spurious-static-error` (16; `use-when` removing the root element, non-ASCII names, AVT
braces), `spurious-dynamic-error` (13), `wrong-error-code` (7) and `missing-function` (7:
`collection()` and `doc-available` under `use-when`; `exsl:node-set` is the same alias as
`msxsl:node-set` in P5-02). Decide whether `collection()` is implemented through the resource
resolver (implementation-defined, note it).

**Acceptance.** As P5-04. Entries that stay have a reason.

## P5-06 XML 1.1 input and output

- [ ] Done

**Scope.** About 13 entries: stylesheets and sources that use XML 1.1 names or namespace
undeclarations (`xml-input`, 7) and output that must write `xmlns:n=""` and the `<b/>` form
(`serialization`, 6). Needs a reader that accepts XML 1.1 and a serializer that writes
namespace undeclarations when `version="1.1"`. Check what `System.Xml` offers on net462,
net8.0 and netstandard2.0 first; if none can read XML 1.1, decide with Stephen whether this is
out of scope for v1 and say so in decisions.md.

**Acceptance.** The entries pass, or the decision to leave them is recorded with the reason.

## P5-07 Implementation limits

- [ ] Done

**Scope.** `xs:decimal` is limited to the 28 digits of `System.Decimal` (3 `math` entries;
design choice: a `BigInteger`-backed decimal, or keep the limit and document it, which also
affects `xs:integer` division and `format-number`); `xsl:number` words in English only (6) and
`format` tokens beyond `1 a A i I` and the digit families (2); one XSLT 3.0 stylesheet that is
out of scope.

**Acceptance.** Each is fixed or has an explicit entry in `implementation-defined.md`.

## P5-08 Performance review

- [ ] Done

**Scope.** Eight `unicode-90` C and Cn tests and `normalize-unicode-008` time out. Find out
whether they are slow because of an algorithm (regex over a large input, normalization) or
because of the harness limit. Add the `bench/` cases to CI as a tracked baseline (a
regression threshold, not a gate) and add a deep-recursion scenario.

**Acceptance.** The nine tests pass or have a measured reason; a benchmark run is recorded in
`docs/` with the machine and date.

## P5-09 Real-world stylesheet corpus

- [ ] Done

**Scope.** G3 checks five stylesheets byte for byte. Add more from real use (DocBook, DITA, and
Stephen's own integration stylesheets) in the differential layer of design.md's testing table:
each is run on a reference processor and compared. The two failing `docbook` tests are the
starting point.

**Acceptance.** At least ten stylesheets in `tests/XTransform.Tests/Stylesheets/RealWorld/`
(Stephen chooses them, as for G3), each byte-identical or explained.

## P5-10 CLI review

- [ ] Done

**Scope.** `src/XTransform.Cli` is the `xtransform` dotnet tool. Review it against what a user
needs: stylesheet and source arguments, `-param`, `-o`, `-it` / `-im`, exit codes that follow
the error model (decisions.md D3), `--version`, messages written to stderr. Add tests that run
it as a process.

**Acceptance.** Documented commands behave as documented; tests run on net8.0.

## P5-11 Public API review

- [ ] Done

**Scope.** List every `public` member in all packages, remove or `internal`-ise what does not
belong, check XML doc comments, and move `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt`.
After this, removing a member is a breaking change (decisions.md D4). Stephen approves the list.

**Acceptance.** `PublicAPI.Unshipped.txt` is empty in every project; the build has no
RS0016 / RS0017 warnings; the list is in the PR description.

## P5-12 Documentation

- [ ] Done

**Scope.** README (what it is, install, five-line example), a user guide (compile, transform,
parameters, extension functions, output, errors), a migration guide from
`XslCompiledTransform` based on `docs/compat-differences.md`, and a page of
implementation-defined behaviour linked from `docs/implementation-defined.md`.

**Acceptance.** Every code sample in the docs is compiled by a test.

## P5-13 Gate G5 run, `1.0.0-rc.1`, stabilisation

- [ ] Done

**Scope.** Run both XSLT shards and QT3, the parity corpus through both paths, the real-world
stylesheets and the unit tests on net8.0 and net462. Bump `Directory.Build.props` to
`1.0.0-rc.1`, build the packages, record the baselines. Publishing to NuGet is a separate manual
step. Then run the stabilisation period decided in P5-01 and fix what it finds.

**Acceptance.** G5 as decided in P5-01; `artifacts/conformance/xslt-summary.md` figures in the
PR; `1.0.0` is not published until Stephen says so.
