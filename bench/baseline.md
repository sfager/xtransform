# Benchmark baseline (P4-27)

Measured on a developer machine (Windows 11, .NET 8.0, Release, `--job short`, three iterations), commit of the P4-27 branch.
Run: `dotnet run -c Release --project bench/XTransform.Benchmarks -- --filter "*LargeInputBenchmarks*" --job short`.

| Benchmark | Mean | What it does |
| --- | --- | --- |
| `LoadLargeDocument` | 434 ms | Loads a generated 52 MB document (480,000 elements with five attributes each) into a `TinyTree` |
| `MillionItemLoop` | 309 ms | `count(for $i in 1 to 1000000 return $i * 2)` |
| `MillionItemSort` | 710 ms | Builds a million numbers and sorts them with `xsl:sort` |

Other measurements (`--measure-load <file>` and `--measure-xslt <xsl> <xml> <mode>` of the same program):

| Measurement | Result |
| --- | --- |
| Load `unicode-90/docs/unicode-C.xml` (54 MB, 1,968,031 nodes) | 1.7 s, peak working set 528 MB |
| `unicode90-Gen-001.xsl`, mode `fn-matches14`, small input (1.1 million `matches` calls) | 3.2 s before, 1.05 s after |
| Full `unicode-90` shard, Debug, no known-failures list | 73 minutes before |
| Full `unicode-90` shard, Release, no known-failures list | 21 minutes after part 1; 13 minutes after part 2 (translate index, cached regex metadata, integer runs) |

**Regression threshold.** A change that makes any of the three benchmarks more than 25% slower than the figure here, or the
`unicode-90` shard more than 25% slower in Release, needs an explanation in its pull request. There is no automated check yet:
the figures depend on the machine, so compare on the same machine before and after.
