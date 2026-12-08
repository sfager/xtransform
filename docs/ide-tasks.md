# IDE task list

Backlog for the Windows WPF XML / XSLT / XPath IDE (`src/XTransform.Ide`). Plan: milestone 1 is the core loop plus an XML tree view.
Order: A, B, C, D, F, G, E, H. Approved by Stephen: a public XPath API, the AvalonEdit and CommunityToolkit.Mvvm packages, and the
projects `XTransform.Ide` and `XTransform.Ide.Tests`.

## IDE-A Public XPath evaluation API

- [x] Done

**Scope.** `XPathExpression`, `XPathEvaluatorOptions`, `XPathResult`, `XPathResultItem` in `XTransform`; optional source positions in `TinyTree`.

**Acceptance.** Documented in interfaces.md; entries in `PublicAPI.Unshipped.txt`; unit tests with exact error codes (`tests/XTransform.Tests/PublicApi/XPathExpressionTests.cs`);
zero warnings on all target frameworks. No parser or evaluator behaviour changed, so no conformance run was needed.

## IDE-B Solution scaffolding

- [ ] Not started
