using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Actualizador estable basado en GitHub Releases y el instalador MSI del proyecto.
    /// </summary>
    public sealed class GitHubLauncherUpdateService : ILauncherUpdateService, IDisposable
    {
        private const string RepositoryMetadataKey = "UpdateRepositoryUrl";
        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttpClient;
        private readonly Uri _repositoryUri;
        private readonly string _updatesRoot;

        public Version CurrentVersion { get; }
        public string RepositoryUrl => _repositoryUri.AbsoluteUri.TrimEnd('/');

        public GitHubLauncherUpdateService()
            : this(
                CreateHttpClient(),
                ResolveRepositoryUri(),
                ResolveCurrentVersion(),
                LauncherPaths.UpdatesRoot,
                ownsHttpClient: true)
        {
        }

        /// <summary>
        /// Constructor inyectable para pruebas sin acceder a Internet.
        /// </summary>
        public GitHubLauncherUpdateService(
            HttpClient httpClient,
            Uri repositoryUri,
            Version currentVersion,
            string? updatesRoot = null)
            : this(
                httpClient,
                repositoryUri,
                currentVersion,
                updatesRoot ?? LauncherPaths.UpdatesRoot,
                ownsHttpClient: false)
        {
        }

        private GitHubLauncherUpdateService(
            HttpClient httpClient,
            Uri repositoryUri,
            Version currentVersion,
            string updatesRoot,
            bool ownsHttpClient)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _repositoryUri = ValidateRepositoryUri(repositoryUri);
            CurrentVersion = NormalizeVersion(currentVersion);
            _updatesRoot = string.IsNullOrWhiteSpace(updatesRoot)
                ? throw new ArgumentException("La carpeta de actualizaciones es obligatoria.", nameof(updatesRoot))
                : Path.GetFullPath(updatesRoot);
            _ownsHttpClient = ownsHttpClient;
        }

        public async Task<LauncherUpdateInfo> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
        {
            var (owner, repository) = GetRepositoryCoordinates(_repositoryUri);
            var apiUri = new Uri(
                $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/latest");

            using var response = await _httpClient.GetAsync(apiUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var release = JObject.Parse(json);
            var tag = release.Value<string>("tag_name")?.Trim() ?? string.Empty;
            if (!TryParseReleaseVersion(tag, out var latestVersion))
            {
                throw new InvalidOperationException($"GitHub publico una etiqueta de version no valida: '{tag}'.");
            }

            var assets = release["assets"] as JArray ?? new JArray();
            var installerToken = assets
                .OfType<JObject>()
                .FirstOrDefault(asset =>
                    asset.Value<string>("name")?.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) == true);

            LauncherUpdateAsset? installer = null;
            if (installerToken != null)
            {
                var installerName = installerToken.Value<string>("name") ?? string.Empty;
                var checksumToken = assets
                    .OfType<JObject>()
                    .FirstOrDefault(asset =>
                        string.Equals(
                            asset.Value<string>("name"),
                            installerName + ".sha256",
                            StringComparison.OrdinalIgnoreCase));

                installer = new LauncherUpdateAsset
                {
                    Name = installerName,
                    DownloadUrl = GetRequiredAbsoluteUri(installerToken, "browser_download_url"),
                    Size = installerToken.Value<long?>("size") ?? 0,
                    Sha256 = NormalizeDigest(installerToken.Value<string>("digest")),
                    ChecksumDownloadUrl = TryGetAbsoluteUri(checksumToken, "browser_download_url")
                };
            }

            return new LauncherUpdateInfo
            {
                CurrentVersion = CurrentVersion,
                LatestVersion = latestVersion,
                ReleaseNotes = release.Value<string>("body") ?? string.Empty,
                ReleasePageUrl = GetRequiredAbsoluteUri(release, "html_url"),
                InstallerAsset = installer
            };
        }

        public async Task<string> DownloadInstallerAsync(
            LauncherUpdateInfo update,
            IProgress<int>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(update);

            if (!update.IsUpdateAvailable)
            {
                throw new InvalidOperationException("No hay una version nueva para descargar.");
            }

            var asset = update.InstallerAsset ??
                throw new InvalidOperationException("La publicacion no contiene un instalador MSI.");

            var expectedSha256 = asset.Sha256;
            if (string.IsNullOrWhiteSpace(expectedSha256) && asset.ChecksumDownloadUrl != null)
            {
                expectedSha256 = await DownloadChecksumAsync(asset.ChecksumDownloadUrl, cancellationToken);
            }

            if (!IsSha256(expectedSha256))
            {
                throw new InvalidOperationException(
                    "La publicacion no incluye una huella SHA-256 valida. La actualizacion fue bloqueada por seguridad.");
            }

            Directory.CreateDirectory(_updatesRoot);
            var safeFileName = Path.GetFileName(asset.Name);
            if (string.IsNullOrWhiteSpace(safeFileName) ||
                !safeFileName.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("El nombre del instalador publicado no es valido.");
            }

            var destinationPath = Path.Combine(_updatesRoot, safeFileName);
            if (File.Exists(destinationPath) &&
                await VerifyFileAsync(destinationPath, expectedSha256, asset.Size, cancellationToken))
            {
                progress?.Report(100);
                return destinationPath;
            }

            var temporaryPath = destinationPath + ".download";
            try
            {
                using var response = await _httpClient.GetAsync(
                    asset.DownloadUrl,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
                response.EnsureSuccessStatusCode();

                var totalBytes = response.Content.Headers.ContentLength ?? asset.Size;
                await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var destination = new FileStream(
                    temporaryPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true))
                {
                    var buffer = new byte[81920];
                    long downloadedBytes = 0;
                    int read;
                    while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                    {
                        await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        downloadedBytes += read;

                        if (totalBytes > 0)
                        {
                            progress?.Report((int)Math.Clamp(downloadedBytes * 100L / totalBytes, 0, 100));
                        }
                    }

                    await destination.FlushAsync(cancellationToken);
                }

                if (!await VerifyFileAsync(temporaryPath, expectedSha256, asset.Size, cancellationToken))
                {
                    throw new InvalidDataException(
                        "La huella del instalador descargado no coincide con la publicada.");
                }

                File.Move(temporaryPath, destinationPath, overwrite: true);
                progress?.Report(100);
                return destinationPath;
            }
            finally
            {
                TryDeleteFile(temporaryPath);
            }
        }

        public bool LaunchInstaller(string installerPath)
        {
            if (string.IsNullOrWhiteSpace(installerPath) ||
                !File.Exists(installerPath) ||
                !string.Equals(Path.GetExtension(installerPath), ".msi", StringComparison.OrdinalIgnoreCase))
            {
                throw new FileNotFoundException("No se encontro el instalador MSI verificado.", installerPath);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "msiexec.exe",
                UseShellExecute = true,
                Verb = "runas"
            };
            startInfo.ArgumentList.Add("/i");
            startInfo.ArgumentList.Add(Path.GetFullPath(installerPath));
            startInfo.ArgumentList.Add("/passive");
            startInfo.ArgumentList.Add("/norestart");

            try
            {
                return Process.Start(startInfo) != null;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (_ownsHttpClient)
            {
                _httpClient.Dispose();
            }
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OffgamerPC-Launcher-Updater/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
            return client;
        }

        private static Uri ResolveRepositoryUri()
        {
            var assembly = Assembly.GetEntryAssembly() ?? typeof(GitHubLauncherUpdateService).Assembly;
            var value = assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute =>
                    string.Equals(attribute.Key, RepositoryMetadataKey, StringComparison.Ordinal))
                ?.Value;

            if (!Uri.TryCreate(value, UriKind.Absolute, out var repositoryUri))
            {
                throw new InvalidOperationException(
                    $"No se configuro {RepositoryMetadataKey} en los metadatos de la aplicacion.");
            }

            return repositoryUri;
        }

        private static Version ResolveCurrentVersion()
        {
            var assembly = Assembly.GetEntryAssembly() ?? typeof(GitHubLauncherUpdateService).Assembly;
            return assembly.GetName().Version ?? new Version(0, 0, 0);
        }

        private static Uri ValidateRepositoryUri(Uri repositoryUri)
        {
            ArgumentNullException.ThrowIfNull(repositoryUri);
            if (!repositoryUri.IsAbsoluteUri ||
                !string.Equals(repositoryUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(repositoryUri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "La URL de actualizaciones debe ser un repositorio HTTPS de github.com.",
                    nameof(repositoryUri));
            }

            GetRepositoryCoordinates(repositoryUri);
            return repositoryUri;
        }

        private static (string owner, string repository) GetRepositoryCoordinates(Uri repositoryUri)
        {
            var parts = repositoryUri.AbsolutePath
                .Trim('/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != 2)
            {
                throw new ArgumentException("La URL debe tener el formato https://github.com/propietario/repositorio.");
            }

            var repository = parts[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase)
                ? parts[1][..^4]
                : parts[1];
            return (parts[0], repository);
        }

        private static bool TryParseReleaseVersion(string tag, out Version version)
        {
            var normalized = tag.Trim();
            if (normalized.StartsWith('v') || normalized.StartsWith('V'))
            {
                normalized = normalized[1..];
            }

            var separatorIndex = normalized.IndexOfAny(['-', '+']);
            if (separatorIndex >= 0)
            {
                normalized = normalized[..separatorIndex];
            }

            if (Version.TryParse(normalized, out var parsed))
            {
                version = NormalizeVersion(parsed);
                return true;
            }

            version = new Version(0, 0, 0);
            return false;
        }

        private static Version NormalizeVersion(Version version)
        {
            return new Version(
                Math.Max(0, version.Major),
                Math.Max(0, version.Minor),
                Math.Max(0, version.Build));
        }

        private async Task<string> DownloadChecksumAsync(Uri checksumUri, CancellationToken cancellationToken)
        {
            using var response = await _httpClient.GetAsync(checksumUri, cancellationToken);
            response.EnsureSuccessStatusCode();
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            var firstToken = text
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? string.Empty;
            return firstToken.Trim().ToLowerInvariant();
        }

        private static async Task<bool> VerifyFileAsync(
            string filePath,
            string expectedSha256,
            long expectedSize,
            CancellationToken cancellationToken)
        {
            var info = new FileInfo(filePath);
            if (expectedSize > 0 && info.Length != expectedSize)
            {
                return false;
            }

            await using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                useAsync: true);
            var hash = await SHA256.HashDataAsync(stream, cancellationToken);
            var actualSha256 = Convert.ToHexString(hash).ToLowerInvariant();
            return string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeDigest(string? digest)
        {
            if (string.IsNullOrWhiteSpace(digest))
            {
                return string.Empty;
            }

            const string prefix = "sha256:";
            return digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? digest[prefix.Length..].Trim().ToLowerInvariant()
                : string.Empty;
        }

        private static bool IsSha256(string value)
        {
            return value.Length == 64 && value.All(Uri.IsHexDigit);
        }

        private static Uri GetRequiredAbsoluteUri(JObject token, string propertyName)
        {
            return TryGetAbsoluteUri(token, propertyName) ??
                throw new InvalidOperationException($"GitHub no devolvio una URL valida para {propertyName}.");
        }

        private static Uri? TryGetAbsoluteUri(JObject? token, string propertyName)
        {
            var value = token?.Value<string>(propertyName);
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null;
        }

        private static void TryDeleteFile(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch
            {
                // El siguiente intento reemplazara el archivo temporal.
            }
        }
    }
}
