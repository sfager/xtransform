# Regenerates tests/XTransform.Tests/Stylesheets/RealWorld/<name>/expected.out with the reference processor,
# System.Xml.Xsl.XslCompiledTransform of .NET Framework. Run it with Windows PowerShell 5.1 (powershell.exe), not pwsh.
# Only valid for stylesheets whose behaviour is the same under XSLT 1.0 and 2.0: the reference is an XSLT 1.0 processor.
#
# What it does for the real-world stylesheets (P5-09):
#  - reads the stylesheet with DTD processing on, because DocBook declares entities in a DTD, and enables document();
#  - loads documents that have a DOCTYPE through eng/StripDoctypeResolver.cs (DocBook's l10n.xml has one, which .NET
#    Framework refuses otherwise); the files on disk are not changed;
#  - writes the output in the encoding the stylesheet asks for (xsl:output encoding), except that UTF-8 has no byte order mark.
# A directory whose name starts with an underscore holds shared stylesheets, not a case, and is skipped.
#
# Usage: powershell -NoProfile -File eng/generate-realworld-expected.ps1
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'StripDoctypeResolver.cs') -ReferencedAssemblies System.Xml
$root = Join-Path $PSScriptRoot '..\tests\XTransform.Tests\Stylesheets\RealWorld' | Resolve-Path

foreach ($dir in Get-ChildItem $root -Directory | Where-Object { -not $_.Name.StartsWith('_') }) {
    $xslt = New-Object System.Xml.Xsl.XslCompiledTransform
    $readerSettings = New-Object System.Xml.XmlReaderSettings
    $readerSettings.DtdProcessing = [System.Xml.DtdProcessing]::Parse
    $readerSettings.XmlResolver = New-Object System.Xml.XmlUrlResolver
    $reader = [System.Xml.XmlReader]::Create((Join-Path $dir.FullName 'style.xsl'), $readerSettings)
    try {
        $xslt.Load($reader, (New-Object System.Xml.Xsl.XsltSettings($true, $false)), (New-Object System.Xml.XmlUrlResolver))
    }
    finally {
        $reader.Dispose()
    }

    $settings = $xslt.OutputSettings.Clone()
    if ($settings.Encoding.WebName -eq 'utf-8') {
        $settings.Encoding = New-Object System.Text.UTF8Encoding($false)   # UTF-8, no BOM
    }
    $settings.NewLineHandling = [System.Xml.NewLineHandling]::None          # keep LF as written

    $out = Join-Path $dir.FullName 'expected.out'
    $stream = [System.IO.File]::Create($out)
    try {
        $writer = [System.Xml.XmlWriter]::Create($stream, $settings)
        $input = [System.Xml.XmlReader]::Create((Join-Path $dir.FullName 'input.xml'))
        try {
            $xslt.Transform($input, (New-Object System.Xml.Xsl.XsltArgumentList), $writer, (New-Object StripDoctypeResolver))
        }
        finally {
            $input.Dispose()
        }
        $writer.Dispose()
    }
    finally {
        $stream.Dispose()
    }

    Write-Host "$($dir.Name): $((Get-Item $out).Length) bytes"
}
