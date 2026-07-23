param(
    [string]$SourceRoot = (Join-Path $PSScriptRoot 'downloadable-fixes-source'),
    [string]$OutputRoot = (Join-Path $PSScriptRoot 'downloadable-fixes-publish'),
    [string]$CatalogBaseUrl = '',
    [string]$CatalogFileName = 'catalog.json',
    [string]$SigningPrivateKeyBase64 = $env:OFFGAMERPC_CATALOG_SIGNING_PRIVATE_KEY,
    [switch]$CleanOutput
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Normalize-UrlBase {
    param([string]$Value)

    $trimmed = [string]$Value
    $trimmed = $trimmed.Trim()
    if ([string]::IsNullOrWhiteSpace($trimmed)) {
        return ''
    }

    return $trimmed.TrimEnd('/')
}

function Get-RequiredString {
    param(
        [pscustomobject]$Metadata,
        [string]$PropertyName,
        [string]$FixId
    )

    $value = [string]$Metadata.$PropertyName
    $value = $value.Trim()
    if ([string]::IsNullOrWhiteSpace($value)) {
        throw "El fix '$FixId' no define '$PropertyName' en metadata.json."
    }

    return $value
}

function Get-OptionalString {
    param(
        [pscustomobject]$Metadata,
        [string]$PropertyName
    )

    $value = [string]$Metadata.$PropertyName
    return $value.Trim()
}

function Get-StringArray {
    param(
        [pscustomobject]$Metadata,
        [string]$PropertyName
    )

    $raw = $Metadata.$PropertyName
    if ($null -eq $raw) {
        return @()
    }

    if ($raw -is [System.Collections.IEnumerable] -and -not ($raw -is [string])) {
        return @($raw | ForEach-Object { [string]$_ } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }

    $single = [string]$raw
    if ([string]::IsNullOrWhiteSpace($single)) {
        return @()
    }

    return @($single.Trim())
}

function Ensure-CleanDirectory {
    param([string]$Path)

    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Recurse -Force
    }

    New-Item -ItemType Directory -Path $Path | Out-Null
}

function Compute-Sha256 {
    param([string]$FilePath)

    return (Get-FileHash -LiteralPath $FilePath -Algorithm SHA256).Hash.ToUpperInvariant()
}

function Write-CatalogSignature {
    param(
        [string]$CatalogPath,
        [string]$PrivateKeyBase64
    )

    if ([string]::IsNullOrWhiteSpace($PrivateKeyBase64)) {
        throw "Falta la clave privada para firmar el catalogo. Define OFFGAMERPC_CATALOG_SIGNING_PRIVATE_KEY con una clave ECDSA P-256 PKCS#8 en Base64."
    }

    $signerRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("OffgamerPCCatalogSigner-" + [System.Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $signerRoot | Out-Null

    try {
        $projectPath = Join-Path $signerRoot 'CatalogSigner.csproj'
        $programPath = Join-Path $signerRoot 'Program.cs'
        Set-Content -LiteralPath $projectPath -Encoding UTF8 -Value @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@
        Set-Content -LiteralPath $programPath -Encoding UTF8 -Value @'
using System.Security.Cryptography;
using System.Text.Json;

if (args.Length != 2)
{
    throw new ArgumentException("Usage: CatalogSigner <catalogPath> <privateKeyBase64>");
}

var catalogPath = args[0];
var privateKey = Convert.FromBase64String(args[1]);
var catalogBytes = File.ReadAllBytes(catalogPath);

using var ecdsa = ECDsa.Create();
ecdsa.ImportPkcs8PrivateKey(privateKey, out _);
var signature = ecdsa.SignData(catalogBytes, HashAlgorithmName.SHA256);

var payload = new
{
    algorithm = "ECDSA-P256-SHA256",
    keyId = "offgamerpc-fixes-v1",
    signature = Convert.ToBase64String(signature)
};

File.WriteAllText(
    catalogPath + ".sig",
    JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
'@

        & dotnet run --project $projectPath -- $CatalogPath $PrivateKeyBase64
        if ($LASTEXITCODE -ne 0) {
            throw "No se pudo firmar el catalogo."
        }
    }
    finally {
        if (Test-Path -LiteralPath $signerRoot) {
            Remove-Item -LiteralPath $signerRoot -Recurse -Force
        }
    }
}

function Build-DownloadUrl {
    param(
        [string]$BaseUrl,
        [string]$RelativeFile
    )

    $normalizedBase = Normalize-UrlBase $BaseUrl
    $relativeUrl = ($RelativeFile -replace '\\', '/').TrimStart('/')

    if ([string]::IsNullOrWhiteSpace($normalizedBase)) {
        return $relativeUrl
    }

    return "$normalizedBase/$relativeUrl"
}

function Load-Metadata {
    param(
        [string]$MetadataPath,
        [string]$FixId
    )

    if (-not (Test-Path -LiteralPath $MetadataPath)) {
        throw "No se encontro metadata.json para el fix '$FixId'."
    }

    return Get-Content -LiteralPath $MetadataPath -Raw | ConvertFrom-Json
}

if (-not (Test-Path -LiteralPath $SourceRoot)) {
    throw "La carpeta fuente no existe: $SourceRoot"
}

if ($CleanOutput) {
    Ensure-CleanDirectory -Path $OutputRoot
} elseif (-not (Test-Path -LiteralPath $OutputRoot)) {
    New-Item -ItemType Directory -Path $OutputRoot | Out-Null
}

$packagesRoot = Join-Path $OutputRoot 'packages'
if (-not (Test-Path -LiteralPath $packagesRoot)) {
    New-Item -ItemType Directory -Path $packagesRoot | Out-Null
}

$catalog = [ordered]@{
    catalogName = 'OffgamerPC Downloadable Fixes'
    version = (Get-Date).ToString('yyyy.MM.dd.HHmmss')
    generatedAt = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    fixes = @()
}

$fixDirectories = Get-ChildItem -LiteralPath $SourceRoot -Directory | Sort-Object Name
foreach ($fixDirectory in $fixDirectories) {
    $fixId = $fixDirectory.Name
    $metadataPath = Join-Path $fixDirectory.FullName 'metadata.json'
    $contentPath = Join-Path $fixDirectory.FullName 'content'

    if (-not (Test-Path -LiteralPath $contentPath)) {
        throw "El fix '$fixId' no tiene carpeta 'content'."
    }

    $metadata = Load-Metadata -MetadataPath $metadataPath -FixId $fixId
    $title = Get-RequiredString -Metadata $metadata -PropertyName 'title' -FixId $fixId
    $gameName = Get-RequiredString -Metadata $metadata -PropertyName 'gameName' -FixId $fixId
    $version = Get-RequiredString -Metadata $metadata -PropertyName 'version' -FixId $fixId
    $category = Get-OptionalString -Metadata $metadata -PropertyName 'category'
    if ([string]::IsNullOrWhiteSpace($category)) {
        $category = 'patch'
    }

    $description = Get-OptionalString -Metadata $metadata -PropertyName 'description'
    $steamAppId = Get-OptionalString -Metadata $metadata -PropertyName 'steamAppId'
    $installSubdirectory = Get-OptionalString -Metadata $metadata -PropertyName 'installSubdirectory'
    $requiredRelativePaths = Get-StringArray -Metadata $metadata -PropertyName 'requiredRelativePaths'

    $explicitDownloadUrl = Get-OptionalString -Metadata $metadata -PropertyName 'downloadUrl'
    $explicitSha256 = Get-OptionalString -Metadata $metadata -PropertyName 'sha256'

    if (-not [string]::IsNullOrWhiteSpace($explicitDownloadUrl)) {
        $downloadUrl = $explicitDownloadUrl
        $sha256 = $explicitSha256
    } else {
        $zipFileName = "$fixId-$version.zip"
        $zipPath = Join-Path $packagesRoot $zipFileName
        if (Test-Path -LiteralPath $zipPath) {
            Remove-Item -LiteralPath $zipPath -Force
        }

        Compress-Archive -Path (Join-Path $contentPath '*') -DestinationPath $zipPath -CompressionLevel Optimal
        $sha256 = Compute-Sha256 -FilePath $zipPath
        $downloadUrl = Build-DownloadUrl -BaseUrl $CatalogBaseUrl -RelativeFile ("packages/$zipFileName")
    }

    $catalog.fixes += [ordered]@{
        id = $fixId
        title = $title
        gameName = $gameName
        category = $category
        description = $description
        version = $version
        steamAppId = $steamAppId
        downloadUrl = $downloadUrl
        sha256 = $sha256
        packageFormat = 'zip'
        installSubdirectory = $installSubdirectory
        requiredRelativePaths = @($requiredRelativePaths)
    }
}

$catalogPath = Join-Path $OutputRoot $CatalogFileName
$catalog | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $catalogPath -Encoding UTF8
Write-CatalogSignature -CatalogPath $catalogPath -PrivateKeyBase64 $SigningPrivateKeyBase64

Write-Host "Catalogo generado en: $catalogPath"
Write-Host "Firma generada en: $catalogPath.sig"
Write-Host "Paquetes generados en: $packagesRoot"
Write-Host "Fixes procesados: $($catalog.fixes.Count)"
