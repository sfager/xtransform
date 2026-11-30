# Regenerates tests/XTransform.Tests/Stylesheets/Xslt10Parity/<case>/expected.out with the
# .NET Framework reference processor System.Xml.Xsl.XslCompiledTransform (decisions.md D6).
# Run it under Windows PowerShell 5.1 (powershell.exe), which loads the .NET Framework
# implementation; PowerShell 7 would load the .NET Core one, whose output can differ.
#
# Usage: powershell -File eng/generate-parity-expected.ps1 [case-name ...]
param([string[]]$Case)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Run with Windows PowerShell 5.1 (powershell.exe): the reference is the .NET Framework XslCompiledTransform.'
}

$root = Join-Path $PSScriptRoot '..\tests\XTransform.Tests\Stylesheets\Xslt10Parity' | Resolve-Path
$dirs = Get-ChildItem $root -Directory
if ($Case) { $dirs = $dirs | Where-Object { $Case -contains $_.Name } }

foreach ($dir in $dirs) {
    try {
        $xslt = New-Object System.Xml.Xsl.XslCompiledTransform
        $xsltSettings = New-Object System.Xml.Xsl.XsltSettings($true, $false)   # document() on, scripts off
        $xslt.Load((Join-Path $dir.FullName 'style.xsl'), $xsltSettings, (New-Object System.Xml.XmlUrlResolver))

        $settings = $xslt.OutputSettings.Clone()
        $settings.Encoding = New-Object System.Text.UTF8Encoding($false)   # UTF-8, no BOM
        $settings.NewLineHandling = [System.Xml.NewLineHandling]::None      # keep LF as written
        $settings.NewLineChars = "`n"                                       # indentation uses LF, not Environment.NewLine

        $readerSettings = New-Object System.Xml.XmlReaderSettings
        $readerSettings.DtdProcessing = [System.Xml.DtdProcessing]::Parse
        $readerSettings.XmlResolver = New-Object System.Xml.XmlUrlResolver

        $out = Join-Path $dir.FullName 'expected.out'
        $stream = [System.IO.File]::Create($out)
        try {
            $reader = [System.Xml.XmlReader]::Create((Join-Path $dir.FullName 'input.xml'), $readerSettings)
            $writer = [System.Xml.XmlWriter]::Create($stream, $settings)
            $xslt.Transform($reader, $null, $writer)
            $writer.Dispose()
            $reader.Dispose()
        }
        finally {
            $stream.Dispose()
        }

        Write-Host "$($dir.Name): $((Get-Item $out).Length) bytes"
    }
    catch {
        Write-Host "$($dir.Name): FAILED $($_.Exception.Message)"
        $expectedPath = Join-Path $dir.FullName 'expected.out'
        if (Test-Path $expectedPath) { Remove-Item $expectedPath }
    }
}
