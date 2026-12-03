# Gate G5 report: `1.0.0-rc.1`

Measured 2026-12-02 on branch `p5-13-g5`. G5 is defined in docs/decisions.md and refined in P5-01.

| Criterion | Result |
| --- | --- |
| Compat plus parity | Parity corpus 101 of 101 pass on net8.0 and net462 (`eng/check-parity.sh`); real-world stylesheets 11 of 11 (`eng/check-realworld.sh`) |
| XSLT 2.0 conformance, 95% | **96.21%**: 7,178 of 7,461 (core shard 5,841 of 6,001, `unicode-90` shard 1,337 of 1,460; 0 unexpected failures) |
| QT3 conformance, 92% | **95.55%**: 14,644 of 15,326, 0 unexpected failures, 679 skipped (579 known failures) |
| Public API reviewed, `PublicAPI.Shipped.txt` complete | Done in P5-11 (570 members) |
| User and migration guides | Done in P5-12; samples are tests |
| `1.0.0-rc.1` and 4-week stabilisation | Packages built (`dotnet pack -c Release -o artifacts/packages`, 7 packages); stabilisation starts when rc.1 is published |
| Unit tests | 5,964 pass on net8.0, 5,963 on net462 (0 failed) |

## Misses

None against the thresholds. The QT3 figure was 90.8% at the start of P5-13 only because `known-failures/g2.txt` still listed 732
tests that already passed; they are removed. Three real fixes (casts of NaN/INF to `FOCA0002`, `resolve-uri`, the QT3 harness's
default element namespace) and an implementation limit on sequence length (`XPDY0130`) closed the remaining clusters that were
cheap to close.

## Known failures that remain (QT3)

679 tests are skipped in the full-evaluation run: 579 known failures (511 in `g2.txt`, 68 in `g1.txt`, each with its symptom) and
about 100 that the pinned filters skip (feature and spec dependencies). The largest symptoms in `g2.txt` are 'expected an error but
the evaluation succeeded' (89 tests) and XPST0008 (undeclared variable); these were the harness not binding the environment's `$name` sources, fixed after rc.1 (86 tests pass). 3 tests need XML 1.1
(`xml-version` dependency); the engine follows XML 1.0. `fn:doc`, `fn:doc-available`, `fn:collection` and `fn:element-with-id`
are not in the standalone XPath library (they exist in XSLT), which accounts for a further group.

## Open items before 1.0.0

- No public way to build an `XdmNode`; no public `collection()` or `doc()` resolver hook (an internal one serves the QT3 harness).
- Decimal division is slow for very long results.
- NuGet publication of `1.0.0-rc.1` is a manual step by Stephen. `1.0.0` is not published until Stephen says so.

## Stabilisation

Four weeks from the publication of rc.1. It ends when no output-changing bug has been found for the last 2 weeks. Bugs found are
fixed with a test and listed in the CHANGELOG.
