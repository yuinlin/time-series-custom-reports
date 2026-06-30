<#
.SYNOPSIS
    Extracts or embeds C# scripts from/to a PerpetuumSoft report .rst file.

.DESCRIPTION
    Extract: Pretty-prints the .rst to a .xml file, then reads all GenerateScript and
    CommonScript attributes and writes each to an individual .cs file in a 'temp-scripts'
    subfolder next to the .rst. A _manifest.json is created to enable reliable
    re-embedding.

    Embed: Reads _manifest.json and updates the .xml attributes from the corresponding
    .cs files, then minifies the .xml back to the .rst.

.EXAMPLE
    .\Edit-ReportScripts.ps1 -RstFile .\DailyAggregateByYear\DailyAggregateByYear.rst -Mode Extract

.EXAMPLE
    .\Edit-ReportScripts.ps1 -RstFile .\DailyAggregateByYear\DailyAggregateByYear.rst -Mode Embed
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$RstFile,

    [Parameter(Mandatory = $true)]
    [ValidateSet('Extract', 'Embed')]
    [string]$Mode
)

$ErrorActionPreference = 'Stop'

$resolvedRstFile = (Resolve-Path $RstFile).Path
$rstDir          = Split-Path $resolvedRstFile -Parent
$baseName        = [System.IO.Path]::GetFileNameWithoutExtension($resolvedRstFile)
$resolvedXmlFile = Join-Path $rstDir "${baseName}.xml"
$scriptsFolder   = Join-Path $rstDir 'temp-scripts'
$manifestFile    = Join-Path $scriptsFolder '_manifest.json'

function ConvertTo-PrettyXml([string]$sourcePath, [string]$destPath) {
    [xml]$xml      = Get-Content $sourcePath -Raw
    $settings          = New-Object System.Xml.XmlWriterSettings
    $settings.Indent   = $true
    $settings.Encoding = [System.Text.Encoding]::UTF8
    $writer = [System.Xml.XmlWriter]::Create($destPath, $settings)
    try   { $xml.Save($writer) }
    finally { $writer.Close() }
}

function ConvertTo-MinifiedRst([string]$sourcePath, [string]$destPath) {
    [xml]$xmlDoc = Get-Content $sourcePath -Raw

    # Strip whitespace-only text nodes left by pretty-printing so the output
    # is a true single-line .rst
    $whitespaceNodes = @($xmlDoc.SelectNodes('//text()[normalize-space(.) = ""]'))
    foreach ($node in $whitespaceNodes) {
        $node.ParentNode.RemoveChild($node) | Out-Null
    }

    $writerSettings               = New-Object System.Xml.XmlWriterSettings
    $writerSettings.Indent        = $false
    $writerSettings.NewLineHandling = [System.Xml.NewLineHandling]::Entitize
    $writerSettings.Encoding      = [System.Text.Encoding]::UTF8
    $writer = [System.Xml.XmlWriter]::Create($destPath, $writerSettings)
    try   { $xmlDoc.Save($writer) }
    finally { $writer.Close() }
}

# Build a human-readable, collision-free filename using Name + id
function Get-NodeLabel([System.Xml.XmlElement]$node) {
    $name = $node.GetAttribute('Name')
    $id   = $node.GetAttribute('id')
    if ($name) { return "${name}_id${id}" }
    return "_id${id}"
}

if ($Mode -eq 'Extract') {
    Write-Host "RST file     : $resolvedRstFile"
    Write-Host "XML file     : $resolvedXmlFile"
    Write-Host "Scripts folder: $scriptsFolder"
    Write-Host ""

    Write-Host "Step 1/2 — Pretty-printing .rst to .xml ..."
    ConvertTo-PrettyXml $resolvedRstFile $resolvedXmlFile
    Write-Host "  Written   : $resolvedXmlFile"
    Write-Host ""

    Write-Host "Step 2/2 — Extracting scripts ..."
    [xml]$xml = Get-Content $resolvedXmlFile -Raw

    if (-not (Test-Path $scriptsFolder)) {
        New-Item -ItemType Directory -Path $scriptsFolder | Out-Null
    }

    $manifest = @()
    $nodes    = $xml.SelectNodes('//*[@GenerateScript or @CommonScript]')

    foreach ($node in $nodes) {
        $label  = Get-NodeLabel $node
        $nodeId = $node.GetAttribute('id')

        foreach ($attrName in @('CommonScript', 'GenerateScript')) {
            if (-not $node.HasAttribute($attrName)) { continue }

            $fileName = "${label}.${attrName}.cs"
            $filePath = Join-Path $scriptsFolder $fileName
            $script   = $node.GetAttribute($attrName)

            # Write without BOM — standard for C# source files
            [System.IO.File]::WriteAllText(
                $filePath,
                $script,
                (New-Object System.Text.UTF8Encoding($false))
            )

            Write-Host "  Extracted : $fileName"

            $manifest += [PSCustomObject]@{
                File      = $fileName
                NodeId    = $nodeId
                Attribute = $attrName
            }
        }
    }

    $manifest | ConvertTo-Json | Set-Content $manifestFile -Encoding UTF8

    Write-Host ""
    Write-Host "Done. $($manifest.Count) script(s) extracted to: $scriptsFolder"
    Write-Host "Edit the .cs files, then run with -Mode Embed to write them back."
}
elseif ($Mode -eq 'Embed') {
    Write-Host "RST file     : $resolvedRstFile"
    Write-Host "XML file     : $resolvedXmlFile"
    Write-Host ""

    if (-not (Test-Path $manifestFile)) {
        throw "Manifest not found: $manifestFile`nRun with -Mode Extract first."
    }
    if (-not (Test-Path $resolvedXmlFile)) {
        throw "XML file not found: $resolvedXmlFile`nRun with -Mode Extract first."
    }

    Write-Host "Step 1/2 — Embedding scripts into .xml ..."
    [xml]$xml = Get-Content $resolvedXmlFile -Raw
    $manifest = Get-Content $manifestFile -Raw | ConvertFrom-Json
    $count    = 0

    foreach ($entry in $manifest) {
        $filePath = Join-Path $scriptsFolder $entry.File

        if (-not (Test-Path $filePath)) {
            Write-Warning "  Skipping missing file: $($entry.File)"
            continue
        }

        $node = $xml.SelectSingleNode("//*[@id='$($entry.NodeId)']")

        if (-not $node) {
            Write-Warning "  Node id=$($entry.NodeId) not found in XML — skipped"
            continue
        }

        $script = [System.IO.File]::ReadAllText($filePath)
        $node.SetAttribute($entry.Attribute, $script)
        Write-Host "  Embedded  : $($entry.File)"
        $count++
    }

    # Save the pretty-printed .xml with the embedded scripts
    $settings          = New-Object System.Xml.XmlWriterSettings
    $settings.Indent   = $true
    $settings.Encoding = [System.Text.Encoding]::UTF8
    $writer = [System.Xml.XmlWriter]::Create($resolvedXmlFile, $settings)
    try   { $xml.Save($writer) }
    finally { $writer.Close() }

    Write-Host ""
    Write-Host "Step 2/2 — Minifying .xml back to .rst ..."
    ConvertTo-MinifiedRst $resolvedXmlFile $resolvedRstFile
    Write-Host "  Written   : $resolvedRstFile"
    Remove-Item $resolvedXmlFile

    Write-Host ""
    Write-Host "Done. $count script(s) embedded. RST saved."
}
