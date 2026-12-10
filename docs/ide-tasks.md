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

- [x] Done

**Scope.** Projects `XTransform.Ide` (WPF, MVVM, manual composition root) and `XTransform.Ide.Tests`, added to the solution; AvalonEdit and CommunityToolkit.Mvvm pinned in `Directory.Packages.props` and recorded in decisions.md D5/D7; `src/Directory.Build.props` applies the polyfill packages to every non-`.NETCoreApp` target (so `net8.0-windows` is left alone).

**Acceptance.** `dotnet build` has zero warnings; the app starts and shows the main window; two view-model tests pass. Not verified here: a Linux build (the Ide projects should build empty there).

## IDE-C App shell and MVVM infrastructure

- [x] Done

**Scope.** Service interfaces with Windows implementations (`IFileService` with byte-order-mark detection, `IFileDialogService`, `IMessageService`); `DocumentViewModel` with `XmlDocumentViewModel` and `XsltDocumentViewModel`; `MainViewModel` (new, open, open recent, save, save as, close, exit, unsaved-changes prompts, recent files); main window with menu, shortcuts, a tab per document, and placeholder panes for the tree and the tool panes. The editor is a plain `TextBox` until IDE-D.

**Not here.** `ITransformService` and `IXPathService` are defined with their implementations in IDE-F and IDE-G (nothing uses them yet); the editor dispatcher abstraction arrives with the first background work, IDE-D. Recent files are in memory only; persistence is IDE-H.

**Acceptance.** `dotnet build` has zero warnings; 36 view-model and file-service tests pass with fake services; the app starts. Encoding rules: a file's byte-order mark is kept on save; a file without one is read and written as UTF-8.

## IDE-D XML editing

- [x] Done

**Scope.** AvalonEdit editor (`XmlEditorView`) with line numbers, XML syntax highlighting, folding, word wrap (View menu), auto-close of start tags, and Format Document (Ctrl+Shift+F); live well-formedness check (400 ms after typing stops, on a background thread, cancelled by the next edit) with red squiggles, an error list in the Messages pane (double-click jumps to the position), and a status-bar summary. Each document keeps its own undo history across tab switches. A document over 20,000,000 characters is neither checked live nor folded.

**Decisions.** The built-in AvalonEdit XML highlighting is used instead of a custom `.xshd` (nothing to maintain; IDE-F adds XSLT colouring on top). The checker parses the DTD's internal subset and resolves nothing external, with the engine's 10,000,000-character entity cap, matching how the engine loads source documents, instead of `DtdProcessing.Prohibit`, which would flag every file with a DOCTYPE as an error.

**Acceptance.** Zero warnings; 86 IDE tests pass (checker, formatter, tag closer, validation scheduling with a fake scheduler, commands, and STA tests that load the real editor view). A rendered window showed colouring, folding, the squiggle and the status summary.

## IDE-F XSLT editing and transform view

- [x] Done

**Scope.** XSLT highlighting (`Resources/Xslt.xshd`: the XML rules plus a colour for `xsl:` elements and for the XPath in `select`, `test`, `match`, `use` and similar attributes). A transformation scenario (`TransformViewModel`): a source and a stylesheet chosen from the open documents (they follow the active tab by kind). Run (F5) compiles and runs the editor's current text on a 256 MB-stack thread and can be cancelled; Auto-run re-runs 800 ms after typing stops. The Transform Output tab shows the principal result and one tab per `xsl:result-document` (kept in memory, never written to disk), highlighted by output method, with "Open in new tab" and "Save as...". The Messages tab lists compile warnings, `xsl:message` output and errors with their codes; double-click jumps to the stylesheet, an included module that is open, or the source.

**Decisions.** Includes and imports resolve against the stylesheet's saved path (none for an unsaved stylesheet). Navigation to a tab that is not showing yet is kept as a pending request on the document and applied when its editor attaches. The engine needed a cancellable run, so `XsltTransformer.Transform(XmlReader?, TextWriter, CancellationToken)` was added: a public API addition, listed in `interfaces.md` and `PublicAPI.Unshipped.txt`.

**Acceptance.** Zero warnings; 138 IDE tests pass (the real engine for the service: output, method, messages, result documents, static, dynamic and source errors, includes, cancellation, deep recursion; view-model scenario, auto-run and navigation tests with fakes; STA tests for highlighting, the output view and pending navigation); 3 engine tests for the new overload. A rendered window showed the highlighting, the result and the message list.

## IDE-G XPath query pane

- [x] Done

**Scope.** The XPath tab: a source chosen from the open XML documents (it follows the active XML tab), a multi-line expression box (Ctrl+Enter runs), a namespace bindings table pre-filled from the source's root element (an empty prefix is the default element namespace; "Refresh from source" refills it), Run and Cancel, a Live option (400 ms after typing in the expression or the source stops), and a history of expressions that evaluated. The result list shows index, kind (element, attribute, ... or the atomic type such as `xs:integer`) and value; the detail box shows the selected node's XML or the atomic value; double-clicking a node shows it in the source editor at its line and column. Errors show their W3C code, and for a syntax or static error the position in the expression.

**Decisions.** Built on the public `XPathExpression` API from IDE-A, with `RecordSourcePositions` on; no engine change. The source is the editor's current text, parsed with the same reader settings as the transformation. Switching the source refills the bindings, discarding edits. History is in memory; persistence is IDE-H. Highlighting the node in the XML tree arrives with IDE-E.

**Acceptance.** Zero warnings; 165 IDE tests pass (the real engine for the service: nodes with positions, attributes, atomic types, default and prefixed namespaces, XPST0081, XPST0003, FOAR0001, source not well-formed, cancellation, root namespace reading; view-model tests with fakes for source following, bindings, run, errors, history, live evaluation, navigation). A rendered window showed a query, its result and the detail box.

## IDE-E XML tree view

- [x] Done

**Scope.** The left pane shows the tree of the active document: elements, attributes (first), text, comments and processing instructions, coloured by kind. An element holding only text shows it inline. Children are created when a node is first expanded, so a large document costs only what is opened. The tree is rebuilt on a background thread 500 ms after typing stops and keeps the last well-formed tree (with a note) while the text is broken, restoring what was expanded and selected. Selecting a node moves the editor's caret to it without taking keyboard focus from the tree; moving the caret (150 ms pause) selects and reveals the node under it, without moving the caret again. The context menu has "Copy XPath" and "Evaluate in XPath pane" (puts the path in the XPath tab and runs it).

**Decisions.** Built from `XDocument` with line info, using the editor checker's reader settings. A node's XPath needs no namespace bindings: a namespaced element is `*:name`, an index `[n]` appears only when there are same-named siblings, and a test runs every node's path through the real XPath engine to confirm it selects exactly that node. No tree for documents over 5,000,000 characters (the status says so). Namespace declarations are not shown as attributes. Which nodes were open and selected is kept per document for the session (see IDE-K), not across runs.

**Acceptance.** Zero warnings; 192 IDE tests pass (parser and path tests including the engine round trip; view-model tests with a fake scheduler for build, lazy children, rebuild, broken text, large documents, tree-to-editor and editor-to-tree sync, send to XPath; STA tests for caret reporting and focus-free navigation). A rendered window showed the tree open to the node under the caret.

## IDE-H Cross-cutting polish and docs

- [x] Done

**Scope.** Settings in `%AppData%\XTransform.Ide\settings.json` (recent files, word wrap, XPath history, window place), tolerant of a missing or damaged file and written atomically. Reload prompt for open files changed elsewhere (checked when the window is activated), a deleted file marked modified. Files open from the command line and by drag-and-drop. Ctrl+Tab and Ctrl+Shift+Tab between documents. Unexpected UI-thread exceptions are logged to `error.log` and reported without closing the IDE; background and unobserved-task exceptions are logged. Accessibility names on the controls that have no text of their own. `docs/ide-design.md`, a README paragraph and the CHANGELOG.

**Decisions.** Changes on disk are noticed on window activation, not with a `FileSystemWatcher` (see `ide-design.md`). Dirty-document prompts on close already existed from IDE-C and are unchanged. JSON through `System.Text.Json` (part of the net8.0 framework: no new package). A window place that is not on any screen is ignored.

**Acceptance.** Zero warnings; 223 IDE tests pass (settings round trip, damaged and hand-edited files, unwritable location, error log, restore and caps, command-line and drop opening, every branch of the external-change check, document cycling, window placement on and off screen).

## IDE-I XSD validation

- [x] Done

**Scope.** XML documents are validated against XML Schema after the well-formedness check, live (400 ms pause) and with F8. The schema is named by `xsi:schemaLocation` / `xsi:noNamespaceSchemaLocation` (relative to the file) or inline, or chosen per document with XML > Assign Schema..., which overrides the hints. Problems show in the Problems list and as squiggles (red errors, amber warnings); the status line says "Valid against ...", "N errors" or "Well-formed (no schema)".

**Decisions.** `System.Xml.Schema` only: no package, project or public API, and the engine stays non-schema-aware. Local files only (a remote schema location is a warning, not a fetch). A problem in a schema file has no position (line 0) and names the file. 200-problem cap. The assigned schema is not persisted across runs. Stylesheets are not validated.

**Acceptance.** Zero warnings; IDE tests pass (validator on real XSDs: valid, bad value with line and column, unexpected element, relative and chosen schemas, chosen beats hint, remote not fetched, missing and broken schema, cap, cancellation, cache invalidation; view-model tests for sequencing, summaries and commands).

## IDE-J Remember assigned schemas

- [x] Done

**Scope.** A schema chosen with XML > Assign Schema (or cleared) is stored in `settings.json` against the document's full path and applied when that file is opened again. An unsaved document's choice is stored when it is first saved; Save As copies it to the new path.

**Decisions.** Part of `AppSettings` (`SchemaAssignments`), no new package. At most 100 files, oldest dropped first; entries for files that no longer exist are dropped when settings are applied; blanks and nulls in a hand-edited file are repaired on load. A schema file that has gone is not dropped: validation reports it as a schema problem so the user sees why.

**Acceptance.** Zero warnings; 256 IDE tests pass (capture, restore on open, clear, unsaved then saved, vanished file, the 100-file cap, repair of a damaged settings file).

## IDE-K Per-document tree state

- [x] Done

**Scope.** Switching tabs and back shows the tree as it was left: the same nodes open and the same node selected, instead of a tree with only the root open.

**Decisions.** The tree view model keeps the open and selected node paths per document in a `ConditionalWeakTable`, saved when the active document changes and used when that document's tree is next built; closed documents are collected with it. Not persisted across runs. A document that was not well-formed when the user left it keeps the state saved before that. A document never shown before still opens its root.

**Acceptance.** Zero warnings; 259 IDE tests pass (3 new: open and selected nodes restored, a closed root stays closed, a new document opens its root).

## IDE-L Grid view (read-only)

- [x] Done

**Scope.** A Text | Grid switch on XML documents (View > Toggle Grid View, Ctrl+Shift+G). The grid is a table of repeating elements around the caret: columns from attributes and child elements, drill-down into nested elements, Up, double-click a row to show it in the text. Read-only; cell editing is IDE-M.

**Decisions.** WPF's built-in `DataGrid` and the tree's parser: no package, project or public API. The context follows the caret; when no child name repeats, every child is a row with an element-name column. The text editor stays alive under the grid.

**Acceptance.** Zero warnings; 285 IDE tests pass (builder: rows, columns, union with gaps, most common name, no repeats, summaries, CDATA, simple values, namespaces, row cap, positions; view model: building, context choice, drill-down and up, rebuild keeping the context, broken text, caret following, row navigation, large document, toggle for XML only). A rendered window showed the table.

## IDE-M Grid cell editing

- [x] Done

**Scope.** Editing in the grid: attribute values, child element text and an element's own text; typing into a gap adds the attribute or child element. Everything else stays read-only (counts, element names, mixed content, CDATA, namespaced gaps). Out of scope: adding, deleting and reordering rows.

**Decisions.** Edits are targeted text changes (`XmlTextEdits`) computed from the parser's line and column, so nothing else in the document moves; no reserialising. A new `DocumentViewModel.ApplyEdit`; `XmlEditorView` now replaces only the differing middle of its text when the view model changes it from outside (one undo step, caret kept; pretty-print benefits too). Edits are refused when the text no longer matches what the grid was built from. No new package or public API.

**Acceptance.** Zero warnings; 350 IDE tests pass (edits on LF, CRLF and CR text, special characters, quotes, prefixed names, nested same-name elements, stale text; view-model edits of each kind, refusals and read-only cells; the editor's minimal replace with one undo step and the caret kept). An edit and a gap fill were also made through the real `DataGrid` in a window.

## IDE-N HTML output preview

- [x] Done

**Scope.** A Source | Preview switch on `html` and `xhtml` results (each result tab, including `xsl:result-document` ones). Preview renders the page with WebView2. Locked down: no scripts, no navigation away (a blocked link can be opened in the default browser on request), no outside requests, no dev tools or context menu.

**Decisions.** New package `Microsoft.Web.WebView2` 1.0.4370.26, approved by Stephen, pinned in `Directory.Packages.props`, noted in decisions.md D7, referenced only by `src/XTransform.Ide` and only on Windows (the non-Windows build is unaffected). The old IE-based `WebBrowser` was rejected (no modern HTML or CSS). The browser is created lazily per preview and released when the tab goes; one shared environment with data under `%LocalAppData%`. Missing runtime or a result over 1,000,000 characters falls back to the source view with a message. Source is the default view; the choice is per result and not remembered.

**Acceptance.** Zero warnings; 382 IDE tests pass (the policy table; the real WebView2 loading a page, not running its script, and refusing an external navigation, skipped where the runtime is missing; too-large result; which output methods can preview).

## IDE-O Grid row operations

- [x] Done

**Scope.** Add row, Duplicate, Delete, Move up and Move down in the grid, from buttons and the context menu, acting on the row holding the current cell. Adding a row when the table is empty is not possible (there is no name to copy); use the text view.

**Decisions.** Targeted text changes in `XmlTextEdits` (`DeleteElement`, `DuplicateElement`, `AddEmptySiblingAfter`, `SwapElements`), one edit and so one undo step each; the element's extent comes from the parser's position plus the end tag found by reading the text. Rows on their own lines are handled as whole lines with the same indentation. The same stale-text refusal as cell edits. No new package or public API.

**Acceptance.** Zero warnings; 410 IDE tests pass (the four edits on LF, CRLF and CR text, multi-line and inline rows, content between swapped rows, stale text; view-model commands, selection targets, end-of-table limits, refusals; the real buttons following the current row and keeping the selection on the duplicate).

## IDE-P Profiler

- [x] Done

**Scope.** A **Profile** tick next to Auto-run; a **Profile** tab with calls, total and self time per template and function, sortable, double-click to find the declaration. Built on the trace listener of PR #146.

**Decisions.** `Services/Profiler` is the listener: a stack of start times, self time = elapsed minus the children's, total charged once per recursion. It takes a clock so tests drive it. The report (`ProfileReport`) travels in `TransformResult.Profile` (null unless `TransformRequest.Profile`). Per-run opt-in, no Ctrl+F5 shortcut yet. No new package or public API.

**Acceptance.** Zero warnings; 430 IDE tests pass (profiler arithmetic incl. nesting and recursion on a fake clock; the real engine through `TransformService`; sorting and navigation view-model tests); the tab was rendered in the real window.

## IDE-Q Debugger

- [x] Done

**Scope.** Breakpoints in the stylesheet (gutter and F9), Debug menu and tab: start/continue, step into/over/out, stop; call stack, variables and context item at a pause; the paused line is marked and shown. Built on the debugger hook of PR #148.

**Decisions.** `Services/DebugSession` implements `IXsltDebugger` and decides when to pause (breakpoint, or the step asked for, measured by template depth); the run thread waits on a semaphore while paused and the UI gets a copy (`DebugSnapshot`) through a poster. `TransformRequest.Debugger` makes `TransformService` compile with `EnableDebugging`. `DebugViewModel` owns the session, the read-only locking and the marked line; breakpoints are line numbers kept on `XsltDocumentViewModel`. Keys: F6/F9/F10/F11 (F5 stays Run). No new package or public API. Not done: remembering breakpoints between runs of the IDE, conditions, watch expressions, stepping that distinguishes function calls.

**Acceptance.** Zero warnings; 459 IDE tests pass (the real engine under a real session: breakpoints, pause at start, into/over/out, snapshots, stop; the view model: states, locking, marked line, results, errors, enabling of Continue while the start command still runs; the editor's breakpoint strip and read-only binding); the paused window was rendered.

## IDE-R Remember breakpoints

- [x] Done

**Scope.** Breakpoints set in a stylesheet come back the next time the IDE opens that file.

**Decisions.** `AppSettings.BreakpointSets` (file, lines, hash of the text), kept like the schema assignments: remembered when a breakpoint changes (a dirty document waits for its save), restored on open only when the file's text hashes the same, repaired on load, capped at 100 files, dropped when the file is gone. The hash keeps line numbers from pointing at the wrong instructions after the file was edited elsewhere. Breakpoints still do not follow edits made in the IDE. No new package or public API.

**Acceptance.** Zero warnings; 467 IDE tests pass (recording, restoring, changed file, unsaved changes, cleared, missing file, bad lines, repair of a hand-edited settings file).

## IDE-S Conditional breakpoints and watches

- [x] Done

**Scope.** A breakpoint can have an XPath condition; the Debug tab lists breakpoints (conditions editable) and watch expressions evaluated at each pause.

**Decisions.** Built on `XsltDebugState.Evaluate` / `EvaluateBoolean` (docs/interfaces.md). `DebugSession` keeps the parked run thread in a work loop so the UI can have expressions evaluated on it; evaluations still queued when the run resumes or stops complete as "not paused". A condition that fails pauses, with a note. Conditions are saved per file with the breakpoints (same text-hash rule). Watches are kept for the life of the IDE only. A ring in the strip marks a conditional breakpoint.

**Acceptance.** Zero warnings; 489 IDE tests pass (the real engine under a real session: condition true/false/failing, evaluation values and errors, not-paused, queued evaluations released; the view model: watches refreshed at each pause, added while paused, removed, breakpoint rows and editing; persistence and repair of conditions); the Debug tab was rendered.

## IDE-T Breakpoints follow edits

- [x] Done

**Scope.** A breakpoint stays on its line of code when the stylesheet is edited in the IDE or reloaded from disk.

**Decisions.** A pure text comparison in the view model (`Services/LineMapper`, called from `XsltDocumentViewModel.TextEdited`) rather than editor anchors: it works for every open document, without WPF, and for reloads. Whole-line edits drop the breakpoints of removed lines; other edits keep the i-th touched line the i-th line. Conditions move with their breakpoints; a reload refreshes the remembered set. The debugger session still locks the documents. No engine or public API change.

**Acceptance.** Zero warnings; 525 IDE tests pass (27 mapping cases, the view model: moves, removal, repeated edits, events, reload, remembered set, restore not shifted; the editor view).

## IDE-U Remember Source / Preview

- [x] Done

**Scope.** HTML results start as Source or Preview the way the user last picked, within a run of the IDE and between runs.

**Decisions.** One global preference (`AppSettings.PreviewHtml`, `TransformViewModel.PreviewHtml`), set only by the user's own pick (`OutputViewModel.ChooseViewMode` raising `ViewModeChosen`), not by the automatic fallback to Source when WebView2 is unavailable. It applies to results created by the next run; non-HTML results ignore it. No engine or public API change.

**Acceptance.** Zero warnings; 532 IDE tests pass (default, preview then next run, back to source, fallback keeps the choice, settings round trip, the view reports the user's pick).

## IDE-V Run with profile (Ctrl+F5)

- [x] Done

**Scope.** One keystroke runs once with profiling on and shows the Profile tab.

**Decisions.** `TransformViewModel.RunProfiledCommand` sets a one-run flag and executes the existing `RunCommand` (one async run command, so cancel, `IsRunning` and the debugger's check are unchanged); the flag is set only when the run can start. The Profile checkbox is not changed. `ProfileShown` tells the window to select the Profile tab, only for a one-off run that produced a profile. No engine or public API change.

**Acceptance.** Zero warnings; 542 IDE tests pass (flag does not leak, checkbox untouched, cannot run while running or without documents, event raised only for a profiled one-off run, key binding, the tab is brought forward).

## IDE-W Local images and CSS in the preview

- [x] Done

**Scope.** Relative images, style sheets and fonts in an HTML result load from disk in the preview.

**Decisions.** The page is served from a private origin (`HtmlPreviewPolicy.PageUrl`) through the existing `WebResourceRequested` handler, so relative addresses resolve without rewriting the HTML; `HtmlPreviewPolicy.ResolveLocalFile` is the one place that decides what may be read (allow-listed kinds, below the stylesheet's then the source's folder, no escapes or outside links, 10 MB). Network addresses stay blocked. On by default with a remembered **Local files** checkbox (`AppSettings.PreviewLocalFiles`, `OutputViewModel.ChooseLocalFiles`). No engine or public API change.

**Acceptance.** Zero warnings; 598 IDE tests pass (51 policy cases incl. traversal, encodings, kinds, size, links; the real web control loads an image and a style from a folder, serves nothing without folders or outside it, and blocks network images; folders per output, the remembered choice, settings). The web control is a separate window, so the window render cannot show the loaded page; the served-resource log is the evidence.
