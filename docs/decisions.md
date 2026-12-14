# Engineering decisions

Decisions that turn the [design](design.md) into rules the code must follow. Each entry
records what was decided and why. Change an entry only by editing it in a commit that
explains the change; never silently diverge from it in code.

Entries marked **Proposed** were drafted with the scaffold and still need Stephen's
sign-off; treat them as binding until changed.

---

## D1. Phase gates (Proposed)

A phase is done when its gate passes in CI on `main`. "In scope" means the test-case
filters in D2. Pass-rate = passed / in scope, counting expected-error tests as passed only
when the error code matches.

| Gate | Criteria |
| --- | --- |
| **G1 — Foundation** | 1. Every in-scope QT3 test expression either parses, or fails with `XPST0003` exactly when the test expects `XPST0003` (≥ 99% agreement; every miss listed in `tests/XTransform.Conformance/known-failures/g1.txt`). 2. The parser never throws anything other than `XPathException` on any QT3 or fuzz input. 3. Unit tests cover every XDM atomic type and every cast-table cell. |
| **G2 — XPath engine** | ≥ 85% of in-scope QT3 tests pass overall, and ≥ 80% in each of the `fn`, `op` and `prod` areas. |
| **G3 — XSLT core** | ≥ 40% of in-scope XSLT tests pass, and 5 real-world stylesheets (chosen by Stephen, stored under `tests/XTransform.Tests/Stylesheets/RealWorld/`) produce byte-identical output to a reference run. NuGet preview `0.3.0-preview.1` published. |
| **G4 — XSLT 2.0 complete** | ≥ 90% of in-scope XSLT tests pass; the XSLT 1.0 parity corpus (D6) matches `XslCompiledTransform` output or every difference is listed in `docs/compat-differences.md`. **Met 2026-11-30 (P4-29):** 7,123 of 7,461 (95.5%). |
| **G5 — 1.0 candidate** | 1. `XTransform.Compat.XslCompiledTransform` exists and the parity corpus (D6) passes through it as well as through `XsltCompiler`. 2. ≥ 95% of in-scope XSLT tests and ≥ 92% of in-scope QT3 tests pass, or each remaining miss has a written reason. 3. Every `public` member is reviewed and `PublicAPI.Shipped.txt` is complete. 4. A user guide and a migration guide from `XslCompiledTransform` are published. 5. `1.0.0-rc.1` is built and a 4-week stabilisation period passes (below). |

**G5 decisions (Stephen, P5-01).** The thresholds in G5 are as above. CI enforces floors that follow the measured state: the combined
XSLT pass-rate floor is **0.95** (measured 95.5%, `xslt-baseline.json` `minimumPassRate`) and the QT3 floor is **0.90** (measured
90.8%, `baseline.json` `minimumPassRate`); the per-shard pass-count floors (5 below the baseline) are unchanged. The QT3 floor stays
below G5's 92% until the tasks that raise it land; raise it in the PR that does. **Stabilisation:** 4 weeks from `1.0.0-rc.1`; it
ends when no bug that changes output has been found for the last 2 weeks. A bug that changes output restarts the 2-week count.

**Update 2026-12-13.** The QT3 CI floor in `baseline.json` is now **0.92**, equal to G5's threshold, and QT3 measures 97.94% (see
docs/g5-report.md). The 0.90 and 90.8% above are the P5-01 figures and are kept as the record of that decision.

**G4 denominator (decided by Stephen, 2026-11-29, P4-01).** The `unicode-90` set stays in the G4 denominator and the 90% threshold
stays. Its generated tests choose the character class they check by the name of their source document (`docs/unicode-Cn.xml`) but
never pass it to the stylesheet, whose `charclass` parameter defaults to `Ll`, so most of them could not pass in any processor. The
conformance harness therefore supplies `charclass` from the name of the source document (`XsltTestRunner`, set `unicode-90` only);
this is a harness decision about a defect in the suite, not an engine behaviour. With it the set passed 922 of 1,460 tests and the
whole run 6,625 of 7,461 (88.8%), 90 passes short of G4, because the test data is Unicode 9.0 and the regex classes used the runtime's
newer character tables. P4-30 moved the regex classes to fixed Unicode 9.0 tables: the set now passes 1,329 and the whole run 7,032 of
7,461 (94.3%), above G4. `eng/check-xslt-baseline.sh` reports the distance to G4 and enforces the floor set in P5-01 (above).

Reference sizes at the pinned commits (counted 2026-11-20 with the D2 filters): about
**15,300** in-scope QT3 tests (`prod` ≈ 5,900, `fn` ≈ 5,700, `op` ≈ 3,300) and about
**7,200** in-scope XSLT tests (`misc` ≈ 3,300, `insn` ≈ 940, `fn` ≈ 820, `type` ≈ 650,
`attr` ≈ 640, `expr` ≈ 580, `decl` ≈ 330). The harness prints the exact counts; use those.

## D2. W3C test suites: pins and filters

Pins live in [`eng/test-suites.env`](../eng/test-suites.env); `eng/fetch-test-suites.sh`
(or `.ps1`) clones them into `.testsuites/` (git-ignored, ~550 MB).

| Suite | Repository | Pinned commit |
| --- | --- | --- |
| QT3 (XPath/XQuery) | https://github.com/w3c/qt3tests | `201a6e466940cdfc727f4babfedcde5332b9f578` (2026-05-14) |
| XSLT | https://github.com/w3c/xslt30-test | `fddf1cf920087e791f13315d68dfbe874d97dc56` (2026-06-10) |

**QT3 filter.** A test case is in scope when its effective `spec` dependency (the test
case's own, otherwise its test set's) includes `XP20`, `XP20+` or `XP10+`, or when it has
no `spec` dependency at all. Exclude tests whose `feature` dependencies include
`schemaImport`, `schemaValidation`, `staticTyping`, `namespace-axis` or `moduleImport`.
Catalog namespace: `http://www.w3.org/2010/09/qt-fots-catalog`; dependencies are
`<dependency type="spec" value="XP20+ XQ10+"/>` (space-separated tokens).

**XSLT filter.** In scope when the effective `<dependencies><spec value="..."/>` includes
`XSLT20`, `XSLT20+` or `XSLT10+`, or there is none. Exclude `feature` values
`schema_aware`, `XSD_1.1`, `streaming`, `higher_order_functions`, `dynamic_evaluation`.
`backwards_compatibility` and `serialization` tests are **in** scope. Catalog namespace:
`http://www.w3.org/2012/10/xslt-test-catalog`.

A dependency with `satisfied="false"` inverts its meaning (the test applies only when the
feature is *absent*); honour it. This covers `year_component_values` as well as `feature`: a test whose
dependency is `year_component_values` with `satisfied="false"` for "support year above 9999" or "support negative year"
expects an overflow error from a processor that lacks that support, and XTransform supports both, so it is out of
scope.

An `on-multiple-match` dependency with value `error` is out of scope: it describes a processor that raises XTRE0540,
and XTransform recovers (docs/implementation-defined.md, XSLT 2.0 §6.4). Tests that expect recovery stay in.

**XML 1.1 (decided by Stephen in P5-06).** Full XML 1.1 is out of scope for v1, because `System.Xml` is the only XML
parser and writer and none of its targets supports it. What works: a source or stylesheet that declares version 1.1
is read as 1.0 with the character checks off, `xsl:output version="1.1"` writes the 1.1 declaration and control
characters as references, and XML 1.0 output that would hold a character XML 1.0 forbids raises SERE0006. What does
not: namespace undeclaration (`xmlns:p=""`) in input or in `undeclare-prefixes` output, name characters beyond the
XML 1.0 Fourth Edition tables in sources and output, and external DTD subsets or entities of source documents (no resolver, for
security; those of a stylesheet module are read only when `XsltCompilerOptions.AllowExternalEntities` is set, decided by Stephen
in P5-09 so that DocBook's entity files work). The 23 `xml-version`, `namespace` and entity tests that need these are known failures with category
`out-of-scope`; the pinned filter is unchanged. Revisit it only with an XML parser and writer of our own.

Update a pin only in a dedicated commit that records the before/after pass-rates.

## D3. Error model

XPath 2.0 and XSLT 2.0 have no try/catch, so every dynamic error ends the evaluation.
Throwing is therefore the right model and costs nothing on the success path.

- One exception hierarchy, rooted at `XTransformException`, carrying an
  `XdmErrorCode` (the error QName, e.g. `err:XPTY0004`), a message, an optional
  `SourceSpan` and, at runtime, the XSLT template stack. Signatures in
  [interfaces.md](interfaces.md#errors).
- **Static errors** are collected, not thrown one at a time: the compiler records
  `Diagnostic`s in a `DiagnosticBag` and `XsltCompiler.Compile` throws one
  `XsltStaticException` listing all of them. The XPath parser stops at the first syntax
  error in an expression (`XPST0003`) but the stylesheet compiler continues with the next
  expression.
- **Dynamic errors** throw `XPathDynamicException` (XPath) or `XsltDynamicException`
  (XSLT-specific codes). `fn:error` throws `XPathDynamicException` with the user's code
  and error object.
- **Non-throwing paths** where the spec needs a yes/no answer: `castable as`,
  `fn:doc-available`, `unparsed-text-available`. These use `Try…` methods (`CastTable.TryCast`)
  and never throw-and-catch internally.
- Error codes are constants in one static class per namespace (`XPathErrors.XPTY0004`,
  `XsltErrors.XTSE0010`), never string literals at the throw site.
- Messages are English, start with a capital, name the offending value or construct, and
  do not end with a period. Example: `Cannot convert xs:string "abc" to xs:integer`.
- Never throw `InvalidOperationException`/`ArgumentException` for anything a stylesheet
  can cause; those are reserved for API misuse by .NET callers.

## D4. Versioning and public API

- **SemVer.** `0.x.y-alpha.N` until G2, `0.x.y-preview.N` from G3, `1.0.0` after G4 plus a
  stabilisation period. Minor version bumps at each gate (G1 → 0.1, G2 → 0.2, ...).
- `VersionPrefix`/`VersionSuffix` live in `Directory.Build.props`; CI appends the build
  number for pre-release packages.
- **Public API tracking.** Every src project uses `Microsoft.CodeAnalysis.PublicApiAnalyzers`.
  New public members go in `PublicAPI.Unshipped.txt` (the build fails otherwise: RS0016).
  At each release, move entries to `PublicAPI.Shipped.txt`. Removing a shipped member
  before 1.0 is allowed but needs a line in `CHANGELOG.md`.
- Keep the public surface small: types are `internal` unless the public API section of the
  design or interfaces.md names them. `InternalsVisibleTo` already covers the test,
  conformance and benchmark projects.
- **Trace API (internal for 1.0, deferred 2026-12-13).** `XsltTransformer.TraceListener` (`IXsltTraceListener`, `XsltTraceFrame`) reports the
  start and end of every declared template and stylesheet function body, for profilers and
  debuggers. It is the only engine hook for tools: with no listener set there is one null check per
  call, the engine reads no clock (a listener times itself), and built-in template rules are not
  reported.
- **Debugger hook (internal for 1.0, deferred 2026-12-13).** `XsltCompilerOptions.EnableDebugging` makes the compiler wrap each instruction (except literal text) in a
  step; `XsltTransformer.Debugger` (`IXsltDebugger.BeforeInstruction`) is asked before each one and pauses the run by not returning.
  A stylesheet compiled without the option has no steps and costs nothing; setting a debugger on one throws
  `InvalidOperationException`. The engine knows nothing of breakpoints or stepping: the host decides, from `Location` and `Depth`.
  The call stack lists templates only (a function body belongs to the template that called it).
  `XsltDebugState.Evaluate` / `EvaluateBoolean` compile an expression against the static context of the instruction about to run
  (its namespaces, the stylesheet's functions, the variables in scope before it) and run it in that step's dynamic context; the
  debugger is not asked about instructions an evaluation runs (a function body), and a result is cut at 1,000 items.

## D5. Target frameworks and polyfills

- Libraries target `net8.0;netstandard2.0;net462`. Tests target `net8.0` everywhere and
  add `net462` on Windows. The CLI, conformance harness and benchmarks are `net8.0` only.
- The IDE (`src/XTransform.Ide`) and its tests are Windows-only WPF: `net8.0-windows`, `UseWPF`. On other operating systems both
  projects evaluate to `net8.0` with no sources (an empty library and an empty test assembly), so `dotnet build` and `dotnet test`
  of the whole solution stay green on Linux CI; the IDE is built and tested only on the Windows CI job.
- Write code against the `netstandard2.0` surface. Use `#if NET8_0_OR_GREATER` only for
  measured hot-path optimisations, and keep both branches covered by tests.
- Compiler-feature polyfills (nullable attributes, `init`, `required`, `IsExternalInit`,
  `Index`/`Range`) come from PolySharp. Do not hand-write polyfill types.
- `string.Contains(char)`, `HashCode`, `Span<T>` APIs on strings and similar newer BCL
  members are not available on `netstandard2.0`; add small internal helpers in
  `XTransform.Xdm/Internal/Compat` when needed.

## D6. XSLT 1.0 parity corpus

- Lives in `tests/XTransform.Tests/Stylesheets/Xslt10Parity/`, one folder per case with
  `style.xsl`, `input.xml` and `expected.out` produced by `System.Xml.Xsl.XslCompiledTransform`.
- Expected outputs are regenerated only on Windows by a test marked
  `[Category("RegenerateParity")]`, run manually.
- Stephen supplies real integration stylesheets; synthetic cases cover each XSLT 1.0
  instruction and function.

## D7. Dependencies

Runtime dependencies are limited to `System.Memory` and `Microsoft.Bcl.AsyncInterfaces`
on older targets. Adding any package — runtime, test or tooling — needs Stephen's approval
and an entry here. Versions are pinned centrally in `Directory.Packages.props`.

IDE packages (approved by Stephen, referenced only by `src/XTransform.Ide`; never by a library):

| Package | Version | Why |
| --- | --- | --- |
| `AvalonEdit` | 6.3.1.120 | Text editor control with syntax highlighting, folding and line numbers; writing one would be a project of its own. |
| `CommunityToolkit.Mvvm` | 8.4.0 | Source-generated `ObservableObject` / `[RelayCommand]`, which removes MVVM boilerplate and is compile-time only. |
| `Microsoft.Web.WebView2` | 1.0.4370.26 | Renders an HTML result in the output preview with the Edge engine; the alternative (the old Internet Explorer `WebBrowser` control) cannot show modern HTML or CSS. Needs the WebView2 runtime on the user's machine; the IDE falls back to the source view when it is missing. |
