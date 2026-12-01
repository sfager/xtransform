# Benchmarks

The scenarios that CI times on every run live in `bench/XTransform.Benchmarks/TrackedScenarios.cs`.
`dotnet bench/XTransform.Benchmarks/bin/Release/net8.0/XTransform.Benchmarks.dll --track [bench/baseline.json]`
runs each one six times (the first is a warm-up), prints the median and, when a baseline file is given, reports a
`REGRESSION` for any scenario more than 3 times slower than the recorded figure and exits with 1.

The CI job `benchmarks` runs it with `continue-on-error`: it is a tracked baseline, not a gate. Shared runners differ
from the machine that recorded the baseline, so a miss is a prompt to look. The wide factor catches an algorithm that
turns quadratic, not a few percent.

BenchmarkDotNet cases for the large inputs (a 52 MB document load, a million-item loop and sort) stay in
`LargeInputBenchmarks.cs` and run on demand (`dotnet run -c Release --project bench/XTransform.Benchmarks`).

## Record of 2026-12-01 (P5-08)

Machine: Snapdragon X Elite (X1E80100, 12 cores, 3.4 GHz), Windows 11, .NET 8.0, Release build. Median of 5 runs,
milliseconds, the transformation run on a thread with a 256 MB stack.

| Scenario | ms | What it covers |
| --- | ---: | --- |
| `range-membership` | 75 | `$c = (32 to 55295)` and two more ranges, for 100,000 values (the shape of `normalize-unicode-008`) |
| `deep-recursion` | 29 | an `xsl:function` that calls itself 5,000 deep |
| `decimal-arithmetic` | 271 | `sum` of 200,000 `xs:decimal` products and quotients |
| `million-item-loop` | 338 | `count(for $i in 1 to 1000000 return $i * 2)` |
| `tokenize-and-regex` | 76 | `tokenize` and `matches` over a 50,000-item string |

## What the P5-08 review found

- **The nine timeouts.** Eight `unicode-90` tests (`C` and `Cn`, 027 to 030) take 1 to 2 seconds alone and in every
  subset of the shard; the entries date from before the `fn:translate` map was indexed. They pass, and so does the
  full shard (1,337 of 1,460, 12 minutes 45 seconds, 0 failures).
- **`normalize-unicode-008`** took 47 seconds because `$c = (65536 to 1114111)` built a million-item sequence for every
  character tested (2.5 GB allocated for 1,000 lines). A value compared with a range is now a bounds test, and the test
  runs in 0.8 seconds.
- **Stack overflow.** A recursion of 5,000 `xsl:function` calls on a default 1 MB thread stack ended the process. Function
  calls were not counted by `MaxRecursionDepth` and nothing checked the stack. Calls of functions and templates now
  raise `XTDE0810` when `RuntimeHelpers.EnsureSufficientExecutionStack` fails. A caller who needs deep recursion runs the
  transformation on a thread with a large stack (the conformance harness uses 256 MB).
- **`xs:decimal` after P5-07.** Arithmetic on small values goes through `BigInteger`. The decimal scenario took 99 ms
  before P5-07 (commit e802fb3) and takes 271 ms now, 2.7 times slower on a micro-benchmark that is nearly all `div`.
  A fast path for `+`, `-` and `*` on small coefficients gained only 7%; division is the cost, and its 28-digit rounding
  rule cannot be left to `System.Decimal`. Not changed; the tracked scenario keeps watch.
