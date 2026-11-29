# Regenerates tests/XTransform.Conformance/known-failures/xslt-g3.txt from one or more .trx files
# produced by an XSLT conformance run (dotnet test ... --logger "trx;LogFileName=<file>").
# Every failed test gets a line "set/test  # [category] [stage] first line of the failure reason".
#
# The category says why the test fails, so that the list can be worked by cause rather than by set:
#   missing-instruction        an XSLT instruction or declaration the engine does not provide
#   missing-function           a function the engine does not provide (XPST0017)
#   static-error-not-raised    the test expects a static error and the stylesheet compiles
#   dynamic-error-not-raised   the test expects a dynamic error and the transformation succeeds
#   wrong-error-code           an error is raised, but not the one the test expects
#   output-mismatch           the result differs from the expected result
#   regex                      regular expression syntax or character classes
#   unicode-version            the test compares with reference results for another Unicode version (regex-classes: 3.1, 5.2 and 6.0; the engine uses 9.0)
#   harness-limit              the harness cannot do what the test needs (network access, files not in the suite)
#   suite-defect               the test is wrong or needs something the suite does not provide
#   performance                the test timed out
#   out-of-scope               needs XSLT 3.0 / XPath 3.x, schema awareness or streaming
#   xml-input                  the stylesheet or source is XML the reader rejects (XML 1.1 names, undeclared entities, odd namespace declarations)
#   spurious-static-error      the engine raises a static error for a stylesheet the test expects to work
#   spurious-dynamic-error     the engine raises a dynamic error where the test expects a result
#   serialization              the serialized text differs from what the test matches (empty-element form, XML 1.1 undeclarations, character escaping)
#   implementation-limit       a documented limit of this engine (decimal range, spelled-out numbers in English only)
#   other                      none of the above
#
# Usage: pwsh eng/generate-xslt-known-failures.ps1 -Trx core.trx,unicode.trx
param(
    [Parameter(Mandatory = $true)][string[]]$Trx,
    [string]$Out = (Join-Path $PSScriptRoot '..\tests\XTransform.Conformance\known-failures\xslt-g3.txt')
)

$ErrorActionPreference = 'Stop'

function Get-Category([string]$name, [string]$stage, [string]$reason) {
    $set = ($name -split '/')[0]
    if ($reason -match 'TimeoutException') { return 'performance' }
    if ($reason -match 'assert evaluation failed') { return 'harness-limit' }
    if ($reason -match 'expand-text') { return 'out-of-scope' }
    if ($reason -match 'not well-formed XML|undeclared entity|Invalid namespace declaration') { return 'xml-input' }
    if ($reason -match "xsl:initial-template|xsl:evaluate|Unexpected character '!'|xsl:iterate|xsl:map|xsl:try|xsl:package|XPath 3|XSLT 3|adaptive|html-version|reserved namespace") { return 'out-of-scope' }
    if ($reason -match 'schema|streaming|xsl:accumulator|xsl:stream') { return 'out-of-scope' }
    if ($set -eq 'regex-classes' -and $reason -match 'assert was false') { return 'unicode-version' }
    if ($set -eq 'regex-syntax-xslt20' -and $reason -match 'assert was false') { return 'unicode-version' }
    if ($set -eq 'unicode-90' -and ($reason -match 'assert was false' -or ($name -match '-023$' -and $reason -match 'FORX0002'))) { return 'suite-defect' }
    if ($reason -match 'but the transformation succeeded') {
        if ($reason -match 'expected error (XTSE|XPST)') { return 'static-error-not-raised' }
        return 'dynamic-error-not-raised'
    }
    if ($reason -match 'expected error \S+, got|any-of: expected error') { return 'wrong-error-code' }
    if ($reason -match 'Unknown function') { return 'missing-function' }
    if ($reason -match 'Unknown XSLT element|not supported|not implemented|NotSupported') { return 'missing-instruction' }
    if ($set -match '^(regex|matches|replace|tokenize|analyze-string)' -or $reason -match 'FORX|regular expression') { return 'regex' }
    if ($reason -match 'could not be read|network|https?://|FOUT1170|FODC0002') { return 'harness-limit' }
    if ($reason -match 'XML differs|assert was false|output does not match|text differs|differs\.') { return 'output-mismatch' }
    if ($reason -match 'expected a result but got') { return ($stage -eq 'Compile' ? 'spurious-static-error' : 'spurious-dynamic-error') }
    return 'other'
}

# Causes found by hand (eng/known-failure-causes.txt) override the inferred category and reason.
$causes = @{}
$causeFile = Join-Path $PSScriptRoot 'known-failure-causes.txt'
if (Test-Path $causeFile) {
    foreach ($line in Get-Content -LiteralPath $causeFile) {
        if ($line -match '^\s*#' -or $line.Trim() -eq '') { continue }
        $parts = $line -split "`t", 3
        if ($parts.Count -eq 3) { $causes[$parts[0]] = @($parts[1], $parts[2]) }
    }
}

$entries = @{}
foreach ($file in $Trx) {
    [xml]$doc = Get-Content -Raw -LiteralPath $file
    $ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
    $ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
    foreach ($r in $doc.SelectNodes('//t:UnitTestResult[@outcome="Failed"]', $ns)) {
        $msg = $r.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)
        $raw = if ($msg) { ($msg.InnerText -split "`n")[0].Trim() } else { 'failed' }
        $stage = if ($raw -match '^\[(Compile|Run|Compare)\]') { $Matches[1] } else { '' }
        # Keep the reason to one short line; collapse numbers' noise but keep the error codes.
        $reason = ($raw -replace '\s+', ' ')
        $category = Get-Category $r.testName $stage $reason
        if ($category -eq 'suite-defect' -and $r.testName -like 'unicode-90/*') {
            # The generated unicode-90 tests cannot pass in any processor, for one of four reasons (see docs/phase-4-tasks.md, P4-26).
            $n = $r.testName
            if ($n -match '-03[35]$') { $reason = 'the stylesheet compares replace() results with the empty content of the c elements (fn-replace3, fn-replace5)' }
            elseif ($n -match '-023$') { $reason = 'the quantifier is {count-2}, negative for a category with fewer than two characters: an invalid regular expression' }
            elseif ($n -match 'unicode90-Cs-') { $reason = 'the document lists no characters: surrogates cannot occur in XML' }
            elseif ($n -match 'unicode90-Cn?-') { $reason = 'U+FFFE and U+FFFF are listed with an empty c attribute: XML cannot hold them' }
            else { $reason = 'the stylesheet range omits U+10000, so a counted category is one character short' }
            $reason = "[$stage] $reason"
        }
        if ($reason.Length -gt 140) { $reason = $reason.Substring(0, 140) + '...' }
        if ($causes.ContainsKey($r.testName)) { $category = $causes[$r.testName][0]; $reason = "[$stage] " + $causes[$r.testName][1] }
        $entries[$r.testName] = "[$category] $reason"
    }
}

$header = @(
    '# xslt-g3.txt - known XSLT conformance misses for gate G3 (XSLT 2.0 filter).',
    '#',
    '# Format: one test-case full name per line ("test-set/test-case"), then "# [category] [stage] reason".',
    '# The categories are described in eng/generate-xslt-known-failures.ps1.',
    '# Listed tests are skipped by the harness; a failing test that is NOT listed fails the run.',
    '# Regenerate with: pwsh eng/generate-xslt-known-failures.ps1 -Trx <core.trx>,<unicode.trx>',
    ''
)
$lines = $entries.GetEnumerator() | Sort-Object Name | ForEach-Object { '{0}  # {1}' -f $_.Name, $_.Value }
Set-Content -LiteralPath $Out -Value ($header + $lines) -Encoding utf8
Write-Host "$($entries.Count) known failures written to $Out"
$entries.Values | ForEach-Object { ($_ -split '\]')[0].TrimStart('[') } | Group-Object | Sort-Object Count -Descending | ForEach-Object { Write-Host ('  {0,-26} {1,5}' -f $_.Name, $_.Count) }
