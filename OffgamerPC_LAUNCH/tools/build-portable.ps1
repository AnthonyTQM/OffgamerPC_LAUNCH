[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64",
    [ValidateSet("true", "false")]
    [string]$SelfContained = "true",
    [string]$UpdateRepositoryUrl = "https://github.com/AnthonyTQM/OffgamerPC_LAUNCH"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-AppVersion {
    param(
        [Parameter(Mandatory = $false)]
        [string]$Version
    )

    if ([string]::IsNullOrWhiteSpace($Version)) {
        return "1.0.0"
    }

    $parts = $Version.Split('.', [System.StringSplitOptions]::RemoveEmptyEntries)
    while ($parts.Count -lt 3) {
        $parts += "0"
    }

    return ($parts[0..2] -join ".")
}

function Get-ProjectPropertyValue {
    param(
        [Parameter(Mandatory = $true)]
        [xml]$ProjectXml,

        [Parameter(Mandatory = $true)]
        [string]$PropertyName
    )

    foreach ($propertyGroup in $ProjectXml.Project.PropertyGroup) {
        foreach ($childNode in $propertyGroup.ChildNodes) {
            if ($childNode.Name -eq $PropertyName -and -not [string]::IsNullOrWhiteSpace($childNode.InnerText)) {
                return $childNode.InnerText
            }
        }
    }

    return $null
}

function Copy-DirectoryContent {
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourceRoot,

        [Parameter(Mandatory = $true)]
        [string]$DestinationRoot
    )

    $sourceRootPath = (Resolve-Path $SourceRoot).Path

    foreach ($file in Get-ChildItem -Path $sourceRootPath -Recurse -File) {
        if ($file.Extension -eq ".pdb") {
            continue
        }

        $relativePath = $file.FullName.Substring($sourceRootPath.Length).TrimStart('\')
        $destinationPath = Join-Path $DestinationRoot $relativePath
        $destinationDirectory = Split-Path -Parent $destinationPath

        New-Item -ItemType Directory -Path $destinationDirectory -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destinationPath -Force
    }
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$projectPath = Join-Path $repoRoot "OffgamerPC_LAUNCH.csproj"
$portableArtifactsPath = Join-Path $repoRoot "artifacts\portable"
$publishPath = Join-Path $portableArtifactsPath "publish\$RuntimeIdentifier"

[xml]$projectXml = Get-Content -Raw $projectPath
$versionNode = Get-ProjectPropertyValue -ProjectXml $projectXml -PropertyName "Version"

if ([string]::IsNullOrWhiteSpace($versionNode)) {
    $versionNode = Get-ProjectPropertyValue -ProjectXml $projectXml -PropertyName "FileVersion"
}

$appVersion = Get-AppVersion -Version $versionNode
$packageFolderName = "OffgamerPC Launcher Portable $appVersion $RuntimeIdentifier"
$packageFolderPath = Join-Path $portableArtifactsPath $packageFolderName
$zipPath = Join-Path $portableArtifactsPath "$packageFolderName.zip"

if (Test-Path -LiteralPath $publishPath) {
    Remove-Item -LiteralPath $publishPath -Recurse -Force
}

if (Test-Path -LiteralPath $packageFolderPath) {
    Remove-Item -LiteralPath $packageFolderPath -Recurse -Force
}

if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}

New-Item -ItemType Directory -Path $portableArtifactsPath -Force | Out-Null

Write-Host "Compilando version portable..."
& dotnet publish $projectPath `
    -c $Configuration `
    -r $RuntimeIdentifier `
    --self-contained $SelfContained `
    -p:UpdateRepositoryUrl=$UpdateRepositoryUrl `
    -o $publishPath

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish de la version portable fallo con codigo $LASTEXITCODE."
}

New-Item -ItemType Directory -Path $packageFolderPath -Force | Out-Null
Copy-DirectoryContent -SourceRoot $publishPath -DestinationRoot $packageFolderPath

Compress-Archive -Path (Join-Path $packageFolderPath '*') -DestinationPath $zipPath -CompressionLevel Optimal

Write-Host ""
Write-Host "Portable generado:"
Write-Host $packageFolderPath
Write-Host ""
Write-Host "ZIP generado:"
Write-Host $zipPath
