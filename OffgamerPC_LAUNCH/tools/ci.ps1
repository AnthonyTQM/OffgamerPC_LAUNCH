[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64",
    [switch]$Package
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$solutionPath = Join-Path $repoRoot "OffgamerPC_LAUNCH.sln"
$appProjectPath = Join-Path $repoRoot "OffgamerPC_LAUNCH.csproj"
$testProjectPath = Join-Path $repoRoot "Tests\OffgamerPC_LAUNCH.Tests.csproj"

Write-Host "Restaurando dependencias..."
& dotnet restore $solutionPath --locked-mode
if ($LASTEXITCODE -ne 0) {
    throw "dotnet restore fallo con codigo $LASTEXITCODE."
}

Write-Host "Compilando aplicacion..."
& dotnet build $appProjectPath -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build de la aplicacion fallo con codigo $LASTEXITCODE."
}

Write-Host "Compilando tests..."
& dotnet build $testProjectPath -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build de tests fallo con codigo $LASTEXITCODE."
}

Write-Host "Ejecutando tests..."
& dotnet test $testProjectPath -c $Configuration --no-build
if ($LASTEXITCODE -ne 0) {
    throw "dotnet test fallo con codigo $LASTEXITCODE."
}

if ($Package) {
    Write-Host "Generando portable..."
    & (Join-Path $PSScriptRoot "build-portable.ps1") -Configuration $Configuration -RuntimeIdentifier $RuntimeIdentifier
    if ($LASTEXITCODE -ne 0) {
        throw "build-portable.ps1 fallo con codigo $LASTEXITCODE."
    }

    Write-Host "Generando instalador..."
    & (Join-Path $PSScriptRoot "build-installer.ps1") -Configuration $Configuration -RuntimeIdentifier $RuntimeIdentifier
    if ($LASTEXITCODE -ne 0) {
        throw "build-installer.ps1 fallo con codigo $LASTEXITCODE."
    }
}

Write-Host "CI local completado correctamente."
