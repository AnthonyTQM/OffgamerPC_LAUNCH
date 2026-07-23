[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$projectPath = Join-Path (Resolve-Path (Join-Path $PSScriptRoot "..")) "OffgamerPC_LAUNCH.csproj"
$content = [System.IO.File]::ReadAllText($projectPath)

foreach ($part in $Version.Split('.')) {
    if ([int]$part -gt 65535) {
        throw "Cada parte de la version debe estar entre 0 y 65535."
    }
}

$replacements = @{
    '<Version>[^<]+</Version>' = "<Version>$Version</Version>"
    '<AssemblyVersion>[^<]+</AssemblyVersion>' = "<AssemblyVersion>$Version.0</AssemblyVersion>"
    '<FileVersion>[^<]+</FileVersion>' = "<FileVersion>$Version.0</FileVersion>"
}

foreach ($entry in $replacements.GetEnumerator()) {
    if (-not [System.Text.RegularExpressions.Regex]::IsMatch($content, $entry.Key)) {
        throw "No se encontro la propiedad esperada: $($entry.Key)"
    }

    $content = [System.Text.RegularExpressions.Regex]::Replace(
        $content,
        $entry.Key,
        $entry.Value,
        1)
}

[System.IO.File]::WriteAllText(
    $projectPath,
    $content,
    [System.Text.UTF8Encoding]::new($false))

Write-Host "Version del launcher actualizada a $Version."
