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

function Get-InstallerVersion {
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

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$installerProjectPath = Join-Path $repoRoot "Installer\OffgamerPC_LAUNCH.Installer.wixproj"
$publishPath = Join-Path $repoRoot "Installer\publish\win-x64"
$artifactsPath = Join-Path $repoRoot "artifacts\installer"

[xml]$projectXml = Get-Content -Raw (Join-Path $repoRoot "OffgamerPC_LAUNCH.csproj")
$versionNode = Get-ProjectPropertyValue -ProjectXml $projectXml -PropertyName "Version"

if ([string]::IsNullOrWhiteSpace($versionNode)) {
    $versionNode = Get-ProjectPropertyValue -ProjectXml $projectXml -PropertyName "FileVersion"
}

$installerVersion = Get-InstallerVersion -Version $versionNode

if (Test-Path $publishPath) {
    Remove-Item -LiteralPath $publishPath -Recurse -Force
}

New-Item -ItemType Directory -Path $artifactsPath -Force | Out-Null
Get-ChildItem -LiteralPath $artifactsPath -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -like "*.msi" -or $_.Name -like "*.msi.sha256" } |
    Remove-Item -Force

Write-Host "Compilando instalador MSI..."
& dotnet build $installerProjectPath `
    -c $Configuration `
    -p:InstallerVersion=$installerVersion `
    -p:LauncherConfiguration=$Configuration `
    -p:LauncherRuntimeIdentifier=$RuntimeIdentifier `
    -p:LauncherSelfContained=$SelfContained `
    -p:UpdateRepositoryUrl=$UpdateRepositoryUrl

if ($LASTEXITCODE -ne 0) {
    throw "dotnet build del instalador fallo con codigo $LASTEXITCODE."
}

$builtMsi =
    Get-ChildItem -Path (Join-Path $repoRoot "Installer\bin\$Configuration") -Filter *.msi -Recurse |
    Sort-Object LastWriteTimeUtc -Descending |
    Select-Object -First 1

if ($null -eq $builtMsi) {
    throw "No se encontro ningun MSI generado en Installer\\bin\\$Configuration."
}

$artifactName = "OffgamerPC Launcher Setup $installerVersion $RuntimeIdentifier.msi"
$artifactPath = Join-Path $artifactsPath $artifactName

Copy-Item -LiteralPath $builtMsi.FullName -Destination $artifactPath -Force

Write-Host ""
Write-Host "MSI generado:"
Write-Host $artifactPath
