# Gate G5 report: `1.0.0-rc.1`

First measured 2026-12-02 on branch `p5-13-g5`; refreshed 2026-12-13 on `main` (40b969f). G5 is defined in docs/decisions.md and
refined in P5-01.

| Criterion | Result |
| --- | --- |
| Compat plus parity | Parity corpus 101 of 101 pass on net8.0 and net462 (`eng/check-parity.sh`); real-world stylesheets 11 of 11 (`eng/check-realworld.sh`). Measured 2026-12-02, not rerun in the refresh |
| XSLT 2.0 conformance, 95% | **96.21%**: 7,178 of 7,461 (core shard 5,841 of 6,001, `unicode-90` shard 1,337 of 1,460; 0 failures, 283 skipped as known failures) |
| QT3 conformance, 92% | **97.94%**: 15,011 of 15,326, 0 failures, 315 skipped (212 known failures, about 100 skipped by the pinned filters). Per area: `fn` 98.5%, `op` 98.3%, `prod` 97.3%, `app` 99.1%, `misc` 94.1%, `xs` 89.0% |
| Public API reviewed, `PublicAPI.Shipped.txt` complete | Done. P5-11 reviewed 570 members; the 2026-12 review added the standalone XPath API (43) and the cancellable `XsltTransformer.Transform` overload (1), 614 in all. `PublicAPI.Unshipped.txt` is empty in every packed project. The trace and debugger API is internal for 1.0 (decisions.md D4); `XTransform.Service` and `XTransform.Web` are not packed |
| User and migration guides | Done in P5-12; samples are tests |
| `1.0.0-rc.1` and 4-week stabilisation | Packages built (`dotnet pack -c Release -o artifacts/packages`, 7 packages: `XTransform`, `Xdm`, `XPath`, `Xslt`, `Serialization`, `Compat`, `Cli`); stabilisation starts when rc.1 is published, which has not happened |
| Unit tests | `XTransform.Tests`: 6,205 pass on net8.0 and 6,194 on net462 (0 failed; 158 and 159 skipped). `XTransform.Ide.Tests`: 599 pass. `XTransform.Cli.Tests`: 35 pass |

The conformance figures are from a Release build on net8.0, which is what CI runs. A Debug build is 3 to 10 times slower and a few
heavy tests (`catalog-004`, `catalog-012`, the `unicode90-*-020` set) then exceed the harness's 20 s per-test limit; the
conformance suites are run in Release (CLAUDE.md). The `unicode-90` shard takes 16 to 27 minutes in CI and about 4 hours on the
development machine used for this refresh.

## Misses

None against the thresholds. The QT3 figure was 90.8% at the start of P5-13 only because `known-failures/g2.txt` still listed 732
tests that already passed; they were removed. Three real fixes (casts of NaN/INF to `FOCA0002`, `resolve-uri`, the QT3 harness's
default element namespace) and an implementation limit on sequence length (`XPDY0130`) closed the remaining clusters that were
cheap to close. Later work (the harness binding the environment's `$name` sources, `fn:doc`, `fn:doc-available`, `fn:collection` and
`fn:element-with-id` in the standalone XPath library, and other fixes) raised QT3 from 95.55% to 97.94%.

## Known failures that remain (QT3)

315 tests are skipped in the full-evaluation run: 212 known failures (144 in `g2.txt`, 68 in `g1.txt`, each with its symptom) and
about 100 that the pinned filters skip (feature and spec dependencies). The largest symptom groups in `g2.txt` are 'expected an
error but the evaluation succeeded', 'expected false but got true' and tests that exceed the harness's 5 s watchdog. A few tests
need XML 1.1 (`xml-version` dependency); the engine follows XML 1.0.

## Open items before 1.0.0

- No public hook to supply a `collection()` (`XPathEvaluatorOptions.ResourceResolver` serves `fn:doc` and `fn:doc-available`; an
  internal source serves the QT3 harness). Building an `XdmNode` is possible through `XPathExpression.LoadDocument`.
- Decimal division is slow for very long results.
- `baseline.json` and `xslt-baseline.json` record older pass counts (QT3 14,745 passed, measured 2026-12-03); their floors still
  hold. Refreshing the recorded counts is a separate change because the floors are gate thresholds.
- NuGet publication of `1.0.0-rc.1` is a manual step by Stephen. `1.0.0` is not published until Stephen says so.

## Stabilisation

Four weeks from the publication of rc.1. It ends when no output-changing bug has been found for the last 2 weeks. Bugs found are
fixed with a test and listed in the CHANGELOG.
