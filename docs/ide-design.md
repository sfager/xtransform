# XTransform IDE: design

A Windows desktop editor for XML, XSLT 2.0 and XPath 2.0 on the XTransform engine, in the spirit of XMLSpy:
open and edit XML, edit a stylesheet and see the result of transforming the source with it, try XPath against
the source, and browse the source as a tree. The backlog and what each part delivered is in
[ide-tasks.md](ide-tasks.md); this page is how it is put together.

Project: `src/XTransform.Ide` (WPF, `net8.0-windows`, MVVM). Tests: `tests/XTransform.Ide.Tests`. On other
platforms both build as empty assemblies so a solution-wide `dotnet build` stays green (`IdeWindows` in the
csproj). Run it with `dotnet run --project src/XTransform.Ide [file ...]`.

## Layers

```
Views         XAML + the thin code-behind that connects window events to commands
ViewModels    all behaviour: documents, transformation scenario, XPath pane, tree, main window
Services      interfaces + implementations: files, dialogs, messages, checker, transform, XPath, settings, scheduler
```

References point down only. A view model never touches a WPF type; it talks to the outside world through a
service interface, so every behaviour is testable with fakes (`tests/XTransform.Ide.Tests/Fakes`). The object
graph is composed by hand in `App.xaml.cs`; there is no container.

| Piece | What it does |
| --- | --- |
| `MainViewModel` | The open documents, the active one, commands (new, open, save, close, format, cycle tabs), recent files, settings capture and restore, external-change checks. Owns the three tool view models below. |
| `DocumentViewModel` (`Xml…`, `Xslt…`) | Text, file path, encoding, dirty flag, debounced well-formedness diagnostics, caret position, pending navigation. |
| `IXmlValidator` / `XmlValidator` | XSD validation of a well-formed XML document (see "Schema validation" below). |
| `TransformViewModel` | A scenario: source + stylesheet chosen from the open documents (they follow the active tab), run/cancel, auto-run, the outputs and the messages. |
| `XPathViewModel` | Source, expression, namespace bindings, run/cancel, live evaluation, results, history. |
| `XmlTreeViewModel` | The tree of the active document; selection and caret stay in step. |

## Engine use

* Transformations use `XsltCompiler` / `XsltTransformer` directly (not the string-in, string-out service), so
  the output method, `xsl:message` output, warnings and error locations are all available. The run is on a
  dedicated 256 MB-stack thread and cancellable (`Transform(XmlReader?, TextWriter, CancellationToken)`).
  `xsl:result-document` output is captured in memory and never written to disk.
* XPath uses the public `XPathExpression` API with source positions recorded, so a result node can be shown
  in the editor.
* Source documents are parsed with the DTD's internal subset read, nothing external resolved, and entity
  expansion capped at 10,000,000 characters, the engine's own defaults.
* Both run on the editor's current text, not what is on disk, so unsaved edits take part.

## Threading

The UI thread owns view models. Anything slow (checking, parsing for the tree, transforming, evaluating) runs
off it. `IWorkScheduler.Schedule(delay, work, deliver)` is the one primitive for "wait for typing to pause,
work on a background thread, deliver on the UI thread, cancel if superseded"; tests substitute a scheduler they
flush by hand, so no test sleeps. Long-running commands are async commands with cancel commands.

## Persistence and robustness

* Settings (`%AppData%\XTransform.Ide\settings.json`): recent files, word wrap, XPath history, the schema chosen for each file, the window's
  place. A missing, damaged or hand-edited file gives defaults and never stops the IDE; writes are atomic
  (temp file then replace) and failures are swallowed. A window place that is no longer on any screen is
  ignored. Recent files that no longer exist are dropped when settings are applied.
* Unsaved changes: closing a tab or the window asks per document (save, discard, cancel).
* Changes made elsewhere: when the window is activated, each open file's last-write time is compared with the
  time recorded when the IDE last read or wrote it. A changed file prompts to reload (warning that unsaved
  edits would be lost); declining keeps the editor's text and marks it modified; a deleted file is marked
  modified so closing prompts to save. Each change is asked about once. This was chosen over a
  `FileSystemWatcher`: no threads, no duplicate events from editors that save in several steps, and it is the
  moment the user can act on the answer.
* Files open from the command line (`XTransform.Ide.exe a.xml b.xsl`; arguments starting with `-` are ignored) and
  by dropping them on the window.
* Unexpected exceptions on the UI thread are written to `%AppData%\XTransform.Ide\error.log`, the user is told
  where it is, and the IDE carries on; exceptions on other threads and unobserved task exceptions are logged.
  Engine and file errors that are expected (a stylesheet with an error, an unreadable file) are results shown
  to the user, never swallowed.

## Keyboard

Ctrl+N / Ctrl+Shift+N new XML / XSLT, Ctrl+O open, Ctrl+S save, Ctrl+Shift+S save as, Ctrl+W close,
Ctrl+Tab / Ctrl+Shift+Tab next / previous document, Ctrl+Shift+F format, F5 run the transformation (tick Profile to time it),
F6 start or continue debugging, F9 breakpoint, F10 / F11 / Shift+F11 step over / into / out, Shift+F6 stop,
Ctrl+Enter run the XPath expression. Key controls carry `AutomationProperties.Name` for screen readers.

## Not in the IDE (yet)

XSLT 3.0.

## Debugging

Click the strip left of the line numbers of a stylesheet (or press **F9**) to set a breakpoint, then **Debug > Start / Continue (F6)**.
The IDE compiles the stylesheet with `XsltCompilerOptions.EnableDebugging` and runs it with `XsltTransformer.Debugger` (docs/interfaces.md);
`Services/DebugSession` is the debugger. The engine asks it before every instruction on the transformation thread; it pauses (by not
returning) at a breakpoint or at the step the user asked for, and hands a copy of the state to the UI. A pause shows the **Debug** tab
(status, the context item, the call stack, the variables), marks the line yellow and brings that document forward.

**Into** (F11) pauses at the next instruction, also inside a called template; **Over** (F10) runs called templates through and pauses
at the next instruction at the same template depth or shallower; **Out** (Shift+F11) pauses back in the calling template; Start from
idle with Into pauses at the first instruction. **Stop** (Shift+F6) ends the run. When the run finishes, its result is shown like that
of a normal run.

Limits: stepping is by instruction, and "depth" is the number of active template calls (a function body is part of the template that
called it, so over and out do not distinguish function calls); the call stack lists templates only; only global variables already
evaluated appear. The source and every stylesheet are read-only during a session, because breakpoints and the marked line are line
numbers, and the Debug tab is locked from editing them. Both the principal stylesheet and an included module that is open can hold breakpoints.

The **Breakpoints** list at the top of the Debug tab shows every breakpoint of every open stylesheet; double-click a row to go to its
line, press Delete to remove it, and type an XPath expression in its **Condition** cell to make it conditional: the engine
evaluates it at that instruction (`XsltDebugState.EvaluateBoolean`, with that point's variables, context item, namespaces and the
stylesheet's functions) and the run pauses only when it is true. A condition that cannot be evaluated (a static error, or a value with
no effective boolean value) pauses anyway and the status line says why. A conditional breakpoint is drawn as a ring with a dot in the
strip. The **Watches** list evaluates its expressions (`XsltDebugState.Evaluate`, shown as text, at most 1,000 items) at every pause,
on the thread that is waiting; a watch added while paused shows its value at once, an error shows its code and message in red, and
when the run is not paused the value reads "(not paused)". Watches last as long as the IDE is open; they are not saved. Evaluating
an expression does not step through the stylesheet functions it calls. Conditions evaluate on the transformation thread at every
hit, so a slow one slows the run.

Breakpoints are remembered between runs of the IDE, per file (`BreakpointSets` in the settings, like the assigned schemas), together
with a hash of the text they were set in: they come back when the file is opened with exactly that text, and not when it was changed
elsewhere in the meantime (the line numbers would point at the wrong instructions). A document with unsaved changes is remembered once
it is saved, because its file does not yet hold the text the lines belong to. The list is capped at 100 files, and files that no longer
exist are dropped.
The conditions are saved with them (`Conditions` beside `Lines`) and are restored under the same rule.

Breakpoints follow edits made in the IDE (and a reload from disk): `Services/LineMapper` compares the text before and after each edit,
finds the one replaced region, and moves each breakpoint with its line, condition included. Lines inserted or deleted above move it;
typing in its line, Enter in the middle of it (it stays on the first half) and lines inserted below leave it; deleting its line, or
joining it into the line above, removes it. Cut and paste of a block is a delete plus an insert, so the breakpoints in it are lost, and
undo restores the text but not a breakpoint that was removed. An edit that is ambiguous (inserting a line identical to its neighbour)
may leave the breakpoint on the twin.

## Profiling

Tick **Profile** next to Auto-run on the Transform Output tab and run: the engine's trace listener (`XsltTransformer.TraceListener`,
docs/interfaces.md) reports each template and function body as it starts and ends, and `Services/Profiler` times them with the
high-resolution clock on the transformation thread. The **Profile** tab then lists, per template or function: calls, **total** time
(including what it called; a recursive template is charged once, for its outermost call) and **self** time (its own body only), with
self time as a share of the whole. Click a column header to sort (self time by default); double-click a row to jump to the
declaration in the stylesheet or the included module. Profiling is off by default because each call costs a few clock reads; the
table is cleared by a run that is not profiled or that fails. Built-in template rules are not listed (the engine does not report
them), and time spent in XPath expressions is part of the self time of the template or function that contains them.

**Ctrl+F5** (also Debug > Run with Profile, and a button beside Run) runs once with profiling on whatever the Profile box says, leaves
the box as it was, and brings the Profile tab forward when the run produced a profile. It is the same run command as F5 (so Cancel
and the one-run-at-a-time rule apply); the one-off flag is set only when a run really starts.

## Schema validation

After the well-formedness check passes for an XML document (not a stylesheet), the same background step validates it against XML
Schema (XSD) with the framework's `XmlSchemaSet`: no new package, and the engine is not involved. The schema comes from
`xsi:schemaLocation` / `xsi:noNamespaceSchemaLocation` on the root element (relative to the document's file) or from an inline schema;
**XML > Assign Schema...** picks an XSD that replaces the document's hints (**Clear Schema** goes back to them; the choice is remembered
per file in the settings, up to 100 files, and applied when the file is opened again; a file that no longer exists is dropped). It runs live with the other check and on demand with F8. Errors appear in the Problems list and as red squiggles,
warnings in amber; a problem inside a schema file has no position and its message starts with the file name. The summary reads
"Valid against ...", "N errors" or "Well-formed (no schema)".

Only local files are loaded: a `http:` schema location is reported as a warning and never fetched. At most 200 problems are
reported. The compiled set for chosen schemas is kept until a file or its write time changes.

## Grid view

An XML document's tab has a **Text | Grid** switch (and **View > Toggle Grid View**, Ctrl+Shift+G); stylesheets have the text editor only. The grid
is a table of one *context element*: the rows are its child elements that repeat (the most common repeated name), or all its children
when nothing repeats (then a first column shows each row's element name); the columns are the attributes and child elements found across
the rows, in the order first seen. A cell is an attribute's value or a child's text. A child that has element children, or several
children of one name, shows a count (`{3 children}`, `{2 x tag}`) and double-clicking it makes that element the context; **Up** goes back.
Double-clicking any other cell shows the row in the text editor (without taking focus).

The context follows the editor's caret (the nearest element around it with repeating children, else with any children), so selecting a
tree node, a Problems entry or an XPath result steers the grid too; drilling down and **Up** override it until the caret moves. The grid
is built from the same parse as the tree (`XmlTreeParser`) on the background scheduler: immediately on switching to Grid, 500 ms after
typing stops, and while the text is not well-formed it keeps the last good table. No grid over 5,000,000 characters; at most 5,000 rows.
The text editor stays alive under the grid, so its undo history, caret and folding are unaffected.

### Editing cells

Attribute values, the text of child elements that hold only text, and an element's own text (rows of simple values) can be edited in
place (double-click, F2, Enter or just type; Enter commits and stays on the cell, Esc cancels). A gap can be filled in: typing into an empty cell adds the attribute
to the row's start tag or a child element at the end of the row (indented like the previous child). A count cell, an element name, text
containing comments, processing instructions or CDATA, and gaps in a column whose names have a namespace (the prefix would be a guess)
are read-only; use the text view for those. Empty text in a gap adds nothing.

An edit is a **targeted change of the document text**, not a rewrite: `XmlTextEdits` finds the node from the line and column the parser
recorded and replaces just the value (escaping `&`, `<`, the quote character, and line breaks and tabs in attributes). Formatting,
comments and the rest of the document stay as they were. The change goes through `DocumentViewModel.ApplyEdit`; the editor replaces
only the part of its text that differs, so it is one undo step (Ctrl+Z in the text view) and the caret and folding elsewhere are kept.
The change is worked out against the text the table was built from: if the document has moved on (typing in the text view, text that is
no longer well-formed) the edit is refused, the cell shows its old value and the status says so. After an edit the table is rebuilt at
once and the selection returns to the cell.

## HTML preview

A result whose output method is `html` or `xhtml` has a **Source | Preview** switch above its text; Preview renders the page with the
WebView2 control (the Edge engine). The browser is created the first time Preview is chosen, with its data in
`%LocalAppData%\XTransform.Ide\WebView2`. If the WebView2 runtime is not installed, or the result is over 1,000,000 characters, the tab
says why and goes back to the source view (for that result only: the saved choice is not changed).

The Source / Preview choice is remembered (`PreviewHtml` in the settings): HTML results of later runs, and of the next run of the IDE,
start the way it was last picked by the user. Results of other output methods are not affected.

A result may come from a stylesheet the user did not write, so the preview is locked down (`HtmlPreviewPolicy`): scripts are off, the page
cannot navigate away (a clicked link is refused and shown in a bar with an **Open in browser** button for `http` and `https` addresses),
new windows and every outside request (images, styles, frames) are blocked, and the dev tools, context menu, accelerator keys and host
objects are off. The package is `Microsoft.Web.WebView2` (decisions.md D7).

The page is served from a private address (`https://xtransform-preview.invalid/`, answered by the program and never looked up on the
network), so that relative addresses in it resolve. **Local files** (a checkbox beside Source | Preview, on by default and remembered
as `PreviewLocalFiles`) lets the page load images (`png jpg gif webp bmp ico svg`), style sheets (`css`) and fonts (`woff woff2 ttf otf`)
named by a relative address from the folder of the stylesheet that was run, and failing that the folder of the source document (an
unsaved document has no folder). Nothing else is read: no other file types, nothing outside those folders (`..`, drive and network
paths are refused, and so is a link that points outside), no file over 10 MB, and `http`, `https` and `file` addresses stay blocked, so
a page can show a local picture but cannot send anything anywhere. Style sheets that `` or use `url()` follow the same rules.
Inline (`data:`) images and styles work as before. Local files are read when the preview is shown; the preview is not refreshed when a
file changes, only on the next run.

### Row operations

The buttons above the table (and its context menu) act on the row holding the current cell: **Add row** (an empty element with the same
name, after that row, or after the last row when none is current), **Duplicate** (a copy right after it), **Delete**, **Move up** and
**Move down** (swap with the neighbouring row; anything between the two rows stays where it was). Like cell edits they are targeted
text changes, one undo step each: a row on lines of its own is added and removed as whole lines with the same indentation, so no blank
lines are left, and a row sharing a line with other markup is changed inline. They are refused, with the same status message, when the
document has moved on since the table was built. After the table rebuilds, the selection goes to the new row, the row that took the
deleted one's place, or the moved row. A new row is empty: fill it in with the cell editors.
