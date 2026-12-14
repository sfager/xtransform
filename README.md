# xtransform
An educational C#/.NET project exploring the development of a custom XSLT 2.0 and XPath 2.0 transformation engine, with future plans for AI-assisted transformation development.

> **Status:** release candidate (`1.0.0-rc.1`). XSLT 2.0 and XPath 2.0 are implemented and measured against the W3C suites:
> 96.2% of the in-scope XSLT tests (7,178 of 7,461) and 97.9% of the QT3 tests (15,011 of 15,326) pass; the pass-rate floors are
> enforced in CI. The package is not on NuGet yet; `1.0.0-rc.1` is built; the stabilisation period starts when it is published (docs/g5-report.md).

## What it is

XTransform is an XSLT 2.0 / XPath 2.0 engine written in C#. .NET's built-in
`XslCompiledTransform` stops at XSLT 1.0; XTransform fills that gap with:

- XSLT 2.0 and XPath 2.0 (basic, non-schema-aware conformance), measured against the W3C test suites
- A compile-once, run-many API that feels native to .NET
- A backwards-compatible mode for XSLT 1.0 stylesheets, plus a drop-in `XslCompiledTransform` replacement
- `net8.0`, `netstandard2.0` and `net462` builds (.NET Framework 4.6.2+)
- A `xtransform` command-line tool ([reference](docs/cli.md))

## Use it

The engine is the `XTransform` package. Compile a stylesheet once, then transform as many documents as you like (an
`XsltExecutable` is thread-safe; an `XsltTransformer` is one run):

<!-- sample: quickstart -->
```csharp
XsltCompiler compiler = new XsltCompiler();
XsltExecutable executable = compiler.Compile(new Uri(Path.GetFullPath("style.xsl")));
using FileStream input = File.OpenRead("in.xml");
using FileStream output = File.Create("out.xml");
executable.CreateTransformer().Transform(input, output);
```

From a shell, the same run is `xtransform -xsl:style.xsl -s:in.xml -o:out.xml`.

On Windows, `src/XTransform.Ide` is an editor for XML and XSLT with a transformation view, an XPath pane and an XML tree
(`dotnet run --project src/XTransform.Ide [file ...]`); see [docs/ide-design.md](docs/ide-design.md).

## Documentation

- [User guide](docs/user-guide.md) — compile, transform, parameters, extension functions, output, errors
- [Migrating from `XslCompiledTransform`](docs/migration-guide.md) and [what differs](docs/compat-differences.md)
- [Command-line tool](docs/cli.md)
- [Implementation-defined behaviour](docs/implementation-defined.md) — what the specifications leave to the processor
- [Design](docs/design.md) — architecture and how each stage works
- [Decisions](docs/decisions.md) — phase gates, test suites, error model, versioning
- [Core interfaces](docs/interfaces.md)
- [Benchmarks](docs/benchmarks.md)
- [IDE design](docs/ide-design.md) and [backlog](docs/ide-tasks.md) — the Windows XML / XSLT / XPath editor
## Building

Requires the .NET 8 SDK or later.

```bash
dotnet build
dotnet test --filter "TestCategory!=Conformance"
```

Conformance tests need the W3C suites (about 550 MB, not stored in this repo):

```bash
eng/fetch-test-suites.sh          # or: pwsh eng/fetch-test-suites.ps1
dotnet test tests/XTransform.Conformance -c Release   # Release, as in CI; Debug is slow enough to hit the per-test timeout
```

## License

[MIT](LICENSE)
