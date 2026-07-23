[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PublishDir,

    [Parameter(Mandatory = $true)]
    [string]$OutputFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-DeterministicGuid {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Value
    )

    $bytes = [System.Text.Encoding]::UTF8.GetBytes($Value.ToLowerInvariant())
    $md5 = [System.Security.Cryptography.MD5]::Create()

    try {
        $hash = $md5.ComputeHash($bytes)
    }
    finally {
        $md5.Dispose()
    }

    return New-Object Guid (,$hash)
}

function Get-StableIdSuffix {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Value
    )

    $bytes = [System.Text.Encoding]::UTF8.GetBytes($Value.ToLowerInvariant())
    $sha256 = [System.Security.Cryptography.SHA256]::Create()

    try {
        $hash = $sha256.ComputeHash($bytes)
    }
    finally {
        $sha256.Dispose()
    }

    return ([System.BitConverter]::ToString($hash) -replace '-', '').Substring(0, 16)
}

function Escape-XmlAttribute {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Value
    )

    return [System.Security.SecurityElement]::Escape($Value)
}

function Get-RelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$BasePath,

        [Parameter(Mandatory = $true)]
        [string]$TargetPath
    )

    $normalizedBasePath = $BasePath.TrimEnd('\') + '\'
    $baseUri = New-Object System.Uri($normalizedBasePath)
    $targetUri = New-Object System.Uri($TargetPath)
    $relativeUri = $baseUri.MakeRelativeUri($targetUri)

    return [System.Uri]::UnescapeDataString($relativeUri.ToString()) -replace '/', '\'
}

$resolvedPublishDir = (Resolve-Path $PublishDir).Path
$generatedDirectory = Split-Path -Parent $OutputFile

if (-not (Test-Path -LiteralPath $resolvedPublishDir -PathType Container)) {
    throw "La carpeta de publish no existe: $resolvedPublishDir"
}

New-Item -ItemType Directory -Path $generatedDirectory -Force | Out-Null

$files =
    Get-ChildItem -Path $resolvedPublishDir -Recurse -File |
    Where-Object {
        $_.Name -ne "OffgamerPC Launcher.exe" -and
        $_.Extension -ne ".pdb"
    } |
    Sort-Object FullName

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">')
$lines.Add('  <Fragment>')
$lines.Add('    <ComponentGroup Id="PublishedFiles" Directory="INSTALLFOLDER">')

foreach ($file in $files) {
    $relativePath = Get-RelativePath -BasePath $resolvedPublishDir -TargetPath $file.FullName
    $subdirectory = [System.IO.Path]::GetDirectoryName($relativePath)
    $idSuffix = Get-StableIdSuffix -Value $relativePath
    $componentId = "PublishedComponent_$idSuffix"
    $fileId = "PublishedFile_$idSuffix"
    $guid = Get-DeterministicGuid -Value $relativePath
    $escapedSource = Escape-XmlAttribute -Value $file.FullName

    if ([string]::IsNullOrWhiteSpace($subdirectory)) {
        $lines.Add("      <Component Id=""$componentId"" Guid=""$guid"" Bitness=""always64"">")
    }
    else {
        $escapedSubdirectory = Escape-XmlAttribute -Value ($subdirectory -replace '/', '\')
        $lines.Add("      <Component Id=""$componentId"" Guid=""$guid"" Bitness=""always64"" Subdirectory=""$escapedSubdirectory"">")
    }

    $lines.Add("        <File Id=""$fileId"" Source=""$escapedSource"" KeyPath=""yes"" />")
    $lines.Add('      </Component>')
}

$lines.Add('    </ComponentGroup>')
$lines.Add('  </Fragment>')
$lines.Add('</Wix>')

[System.IO.File]::WriteAllLines($OutputFile, $lines)
