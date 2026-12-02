# The `xtransform` command-line tool

```
xtransform -xsl:<stylesheet> (-s:<source> | -it:<template>) [options] [name=value ...]
```

| Argument | Meaning |
| --- | --- |
| `-xsl:<file>` | The stylesheet (required). |
| `-s:<file>` | The source document. `-s:-` reads standard input. |
| `-o:<file>` | Write the principal result to this file; the default is standard output. |
| `-it:<name>` | Start from this named template instead of applying templates to a source document. A local name or `{uri}local`. |
| `-im:<name>` | The initial mode, written like `-it`. |
| `name=value` | A global `xsl:param`. The value is untyped, so the declared `as` type converts it (XSLT 2.0 §9.5). A name the stylesheet does not declare is a usage error. |
| `-ee` | Read the external entities and DTD subset of the stylesheet (`XsltCompilerOptions.AllowExternalEntities`, off by default). |
| `-wx` | A compile-time warning fails the run (`TreatWarningsAsErrors`). |
| `-quiet` | Do not write warnings. |
| `-?`, `-h`, `--help` | Show the help. |
| `--version` | Show the version. |

Either `-s` or `-it` is required. The tool has no other input: `xsl:result-document` writes files next to the `-o` file (or in
the current directory), creating directories as needed.

## Output and exit codes

* The principal result is written only when the run succeeds. A failed run never leaves a half-written file, and an existing
  `-o` file is left as it was. The result is held in memory until then.
* Errors, warnings and `xsl:message` output go to standard error; the result alone goes to standard output.
* Errors are written as `file(line,col): error CODE: message`, one per static error, with the template stack after a dynamic
  error. The code is the W3C error code (decisions.md D3).

| Exit code | Meaning |
| --- | --- |
| 0 | The run succeeded. A warning does not change it. |
| 1 | A static error in the stylesheet, a dynamic error (including `xsl:message terminate="yes"`, `XTMM9000`), or a document that is not well-formed. |
| 2 | The command line is wrong. |
| 3 | A file could not be read or written. |
