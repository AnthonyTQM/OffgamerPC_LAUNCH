using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Text.Json;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using Microsoft.Win32;
using OffgamerPC_LAUNCH.Services;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models;

namespace OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Services
{
    /// <summary>
    /// Sincroniza un catalogo remoto de fixes, cachea sus paquetes localmente y los aplica sobre instalaciones detectadas.
    /// </summary>
    public sealed class DownloadableFixesCatalogService : IDownloadableFixesCatalogService
    {
        private const int MaxLogEntries = 160;
        private const string DefaultCatalogUrl = "https://raw.githubusercontent.com/AnthonyTQM/offgamerpc-fixes/main/catalog.json";
        private const string CatalogSignatureExtension = ".sig";
        private const string RequiredSignatureAlgorithm = "ECDSA-P256-SHA256";
        private const string RequiredSignatureKeyId = "offgamerpc-fixes-v1";
        private const string TrustedCatalogPublicKeyBase64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEanMiBYauGLieykNa0qAHYfyoFYJl7//j8rQF5r5p8pkQa7mei7RiteEFvMQGzQUBz9zLM8A1DVe+HSjGp41Zdw==";
        private const long MaxRemotePackageBytes = 512L * 1024L * 1024L;
        private const long MaxExtractedPackageBytes = 1024L * 1024L * 1024L;
        private const int MaxZipEntries = 20000;
        private const int MaxZipCompressionRatio = 100;
        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        private readonly object _sync = new();
        private readonly SemaphoreSlim _operationSemaphore = new(1, 1);
        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private DownloadableFixesConfigModel _config;
        private DownloadableFixesStateModel _state;
        private DownloadableFixCatalogManifestModel _catalog;
        private bool _disposed;

        /// <summary>
        /// Inicializa el modulo cargando configuracion, estado y cache del ultimo catalogo sincronizado.
        /// </summary>
        public DownloadableFixesCatalogService()
        {
            LauncherPaths.EnsureDirectories();
            _config = LoadConfig();
            _state = LoadState();
            _catalog = LoadCatalogCache();
            WriteLog("Modulo de fixes descargables inicializado.");
            PersistState();
        }

        /// <summary>
        /// Se dispara cuando cambia el estado interno y la UI debe reconstruir el panel.
        /// </summary>
        public event EventHandler? StateChanged;
        public event EventHandler<DownloadProgressEventArgs>? DownloadProgressChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo.
        /// </summary>
        /// <returns>Snapshot listo para renderizar en el frontend.</returns>
        public DownloadableFixesSnapshotModel GetSnapshot()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                return BuildSnapshot();
            }
        }

        /// <summary>
        /// Sincroniza el catalogo configurado, valida el manifest y actualiza el cache local.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public DownloadableFixesCommandResult RefreshCatalog()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
            }

            if (!_operationSemaphore.Wait(0))
            {
                return new DownloadableFixesCommandResult("info", "Ya hay una operacion del catalogo en curso.");
            }

            try
            {
                var result = RefreshCatalogCore();
                RaiseStateChanged();
                return result;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// Refresca el catalogo al iniciar solo si la configuracion lo permite.
        /// </summary>
        /// <returns>Resultado resumido del intento automatico.</returns>
        public DownloadableFixesCommandResult AutoRefreshIfEnabled()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                if (!_config.AutoRefreshOnStartup)
                {
                    return new DownloadableFixesCommandResult("info", "Sincronizacion automatica desactivada.");
                }

                if (string.IsNullOrWhiteSpace(_config.CatalogUrl))
                {
                    return new DownloadableFixesCommandResult("info", "No hay catalogo configurado.");
                }
            }

            if (!_operationSemaphore.Wait(0))
            {
                return new DownloadableFixesCommandResult("info", "Ya hay una operacion del catalogo en curso.");
            }

            try
            {
                var result = RefreshCatalogCore(isAutomatic: true);
                RaiseStateChanged();
                return result;
            }
            finally
            {
                _operationSemaphore.Release();
            }
        }

        /// <summary>
        /// Persiste una nueva configuracion general del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public DownloadableFixesCommandResult SaveConfiguration(DownloadableFixesConfigModel config)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                var normalizedCatalogUrl = NormalizeLocationCandidate(config?.CatalogUrl) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(normalizedCatalogUrl))
                {
                    try
                    {
                        _ = ResolveSourceLocation(normalizedCatalogUrl);
                    }
                    catch (Exception ex)
                    {
                        return new DownloadableFixesCommandResult("error", $"La ruta del catalogo no es valida: {ex.Message}");
                    }
                }

                var manualDirs = CloneManualGameDirs(_config.ManualGameDirs);
                if (config?.ManualGameDirs != null)
                {
                    manualDirs = NormalizeManualGameDirs(config.ManualGameDirs);
                }

                _config = new DownloadableFixesConfigModel
                {
                    CatalogUrl = normalizedCatalogUrl,
                    AutoRefreshOnStartup = config?.AutoRefreshOnStartup ?? true,
                    CreateBackupBeforeApply = config?.CreateBackupBeforeApply ?? true,
                    ManualGameDirs = manualDirs
                };

                WriteJson(LauncherPaths.DownloadableFixesConfigFilePath, _config);
                WriteLog("Configuracion del catalogo descargable guardada.");
                PersistState();
            }

            RaiseStateChanged();
            return new DownloadableFixesCommandResult("success", "Configuracion guardada.");
        }

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public DownloadableFixesCommandResult ResetConfiguration()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                _config = CreateDefaultConfig();
                WriteJson(LauncherPaths.DownloadableFixesConfigFilePath, _config);
                WriteLog("Configuracion del catalogo descargable restaurada.");
                PersistState();
            }

            RaiseStateChanged();
            return new DownloadableFixesCommandResult("success", "Configuracion restaurada.");
        }

        /// <summary>
        /// Guarda una ruta manual del juego para un fix concreto.
        /// </summary>
        /// <param name="fixId">Identificador del fix.</param>
        /// <param name="gameDir">Ruta seleccionada por el usuario.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public DownloadableFixesCommandResult SaveManualGameDirectory(string fixId, string gameDir)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                if (string.IsNullOrWhiteSpace(fixId))
                {
                    return new DownloadableFixesCommandResult("error", "No se recibio el identificador del fix.");
                }

                var normalizedGameDir = NormalizePathCandidate(gameDir);
                if (string.IsNullOrWhiteSpace(normalizedGameDir) || !Directory.Exists(normalizedGameDir))
                {
                    return new DownloadableFixesCommandResult("error", "La carpeta seleccionada no existe.");
                }

                var manualDirs = CloneManualGameDirs(_config.ManualGameDirs);
                manualDirs[fixId.Trim()] = normalizedGameDir;
                _config.ManualGameDirs = manualDirs;

                WriteJson(LauncherPaths.DownloadableFixesConfigFilePath, _config);
                WriteLog($"Ruta manual guardada para {fixId}: {normalizedGameDir}");
                PersistState();
            }

            RaiseStateChanged();
            return new DownloadableFixesCommandResult("success", "Ruta manual guardada.");
        }

        /// <summary>
        /// Elimina la ruta manual almacenada para un fix concreto.
        /// </summary>
        /// <param name="fixId">Identificador del fix.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public DownloadableFixesCommandResult ClearManualGameDirectory(string fixId)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                if (string.IsNullOrWhiteSpace(fixId))
                {
                    return new DownloadableFixesCommandResult("error", "No se recibio el identificador del fix.");
                }

                var manualDirs = CloneManualGameDirs(_config.ManualGameDirs);
                if (!manualDirs.Remove(fixId.Trim()))
                {
                    return new DownloadableFixesCommandResult("info", "No habia una ruta manual guardada para este fix.");
                }

                _config.ManualGameDirs = manualDirs;
                WriteJson(LauncherPaths.DownloadableFixesConfigFilePath, _config);
                WriteLog($"Ruta manual eliminada para {fixId}.");
                PersistState();
            }

            RaiseStateChanged();
            return new DownloadableFixesCommandResult("success", "Ruta manual eliminada.");
        }

        /// <summary>
        /// Descarga si hace falta y aplica el fix solicitado sobre la carpeta del juego resuelta.
        /// </summary>
        /// <param name="fixId">Identificador del fix.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public DownloadableFixesCommandResult ApplyFix(string fixId)
        {
            DownloadableFixesCommandResult result;

            if (!_operationSemaphore.Wait(0))
            {
                return new DownloadableFixesCommandResult("info", "Ya hay una operacion del catalogo en curso.");
            }

            try
            {
                lock (_sync)
                {
                    ThrowIfDisposed();
                    result = ApplyFixCore(fixId);
                    PersistState();
                }
            }
            finally
            {
                _operationSemaphore.Release();
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Marca el modulo como descartado y evita accesos posteriores.
        /// </summary>
        public void Dispose()
        {
            lock (_sync)
            {
                _disposed = true;
            }
        }

        private DownloadableFixesConfigModel LoadConfig()
        {
            var configFileExists = File.Exists(LauncherPaths.DownloadableFixesConfigFilePath);
            var config = ReadJson<DownloadableFixesConfigModel>(LauncherPaths.DownloadableFixesConfigFilePath) ?? CreateDefaultConfig();
            var normalizedCatalogUrl = NormalizeLocationCandidate(config.CatalogUrl) ?? string.Empty;
            var shouldPersist = !configFileExists;

            if (string.IsNullOrWhiteSpace(normalizedCatalogUrl))
            {
                normalizedCatalogUrl = DefaultCatalogUrl;
                shouldPersist = true;
            }

            if (!string.Equals(config.CatalogUrl, normalizedCatalogUrl, StringComparison.Ordinal))
            {
                shouldPersist = true;
            }

            config.CatalogUrl = normalizedCatalogUrl;
            config.ManualGameDirs = NormalizeManualGameDirs(config.ManualGameDirs);

            if (shouldPersist)
            {
                WriteJson(LauncherPaths.DownloadableFixesConfigFilePath, config);
            }

            return config;
        }

        private static DownloadableFixesConfigModel CreateDefaultConfig()
        {
            return new DownloadableFixesConfigModel
            {
                CatalogUrl = DefaultCatalogUrl,
                AutoRefreshOnStartup = true,
                CreateBackupBeforeApply = true,
                ManualGameDirs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            };
        }

        private DownloadableFixesStateModel LoadState()
        {
            var state = ReadJson<DownloadableFixesStateModel>(LauncherPaths.DownloadableFixesStateFilePath) ?? new DownloadableFixesStateModel();
            state.Packages ??= new List<DownloadableFixPackageStateModel>();
            state.Logs ??= new List<DownloadableFixLogEntryModel>();
            state.CatalogSource = NormalizeLocationCandidate(state.CatalogSource) ?? string.Empty;

            if (!File.Exists(LauncherPaths.DownloadableFixesStateFilePath))
            {
                WriteJson(LauncherPaths.DownloadableFixesStateFilePath, state);
            }

            return state;
        }

        private DownloadableFixCatalogManifestModel LoadCatalogCache()
        {
            var catalog = ReadJson<DownloadableFixCatalogManifestModel>(LauncherPaths.DownloadableFixesCatalogCacheFilePath) ?? new DownloadableFixCatalogManifestModel();
            catalog.Fixes ??= new List<DownloadableFixManifestItemModel>();
            return NormalizeCatalog(catalog);
        }

        private DownloadableFixesSnapshotModel BuildSnapshot()
        {
            var snapshot = new DownloadableFixesSnapshotModel
            {
                Config = CloneConfig(_config),
                CatalogName = string.IsNullOrWhiteSpace(_catalog.CatalogName) ? "Catalogo descargable" : _catalog.CatalogName,
                CatalogVersion = string.IsNullOrWhiteSpace(_state.CatalogVersion) ? "Sin sincronizar" : _state.CatalogVersion,
                LastRefreshAt = string.IsNullOrWhiteSpace(_state.LastRefreshAt) ? "Nunca" : _state.LastRefreshAt,
                CacheRoot = LauncherPaths.DownloadableFixesPackagesRoot,
                LastError = _state.LastError,
                Logs = CloneLogs(_state.Logs)
            };

            var steamLibraries = GetSteamLibraryPaths();
            var resolutionCache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            var downloadedCount = 0;
            var readyCount = 0;

            foreach (var fix in _catalog.Fixes.OrderBy(item => item.GameName, StringComparer.OrdinalIgnoreCase).ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase))
            {
                var packageState = GetPackageState(fix.Id);
                var manualGameDir = GetManualGameDirectory(fix.Id);
                var resolvedGameDir = ResolveGameDirectory(fix, steamLibraries, resolutionCache);
                var targetExists = !string.IsNullOrWhiteSpace(resolvedGameDir) && Directory.Exists(resolvedGameDir);
                var targetLooksValid = targetExists && ContainsRequiredPaths(resolvedGameDir!, fix.RequiredRelativePaths);
                var displayGameDir = targetExists
                    ? resolvedGameDir!
                    : !string.IsNullOrWhiteSpace(manualGameDir)
                        ? manualGameDir
                        : resolvedGameDir ?? "No detectado";
                var isDownloaded = IsCurrentPackageReady(fix, packageState);
                var appliedStatus = BuildAppliedStatus(fix, packageState, resolvedGameDir, targetLooksValid, isDownloaded);

                if (isDownloaded)
                {
                    downloadedCount++;
                }

                if (isDownloaded && targetLooksValid)
                {
                    readyCount++;
                }

                snapshot.Fixes.Add(new DownloadableFixListItemModel
                {
                    Id = fix.Id,
                    Title = fix.Title,
                    GameName = fix.GameName,
                    Category = fix.Category,
                    Description = fix.Description,
                    Version = fix.Version,
                    SteamAppId = fix.SteamAppId,
                    ResolvedGameDir = string.IsNullOrWhiteSpace(displayGameDir) ? "No detectado" : displayGameDir,
                    DownloadStatus = isDownloaded ? "Cacheado" : "Pendiente",
                    ApplyStatus = appliedStatus,
                    LastDownloadedAt = string.IsNullOrWhiteSpace(packageState?.DownloadedAt) ? "Nunca" : packageState!.DownloadedAt,
                    LastAppliedAt = string.IsNullOrWhiteSpace(packageState?.LastAppliedAt) ? "Nunca" : packageState!.LastAppliedAt,
                    CachedPackagePath = packageState?.CachedPackagePath ?? string.Empty,
                    LastBackupDir = packageState?.LastBackupDir ?? string.Empty,
                    LastCopiedFileCount = packageState?.LastCopiedFileCount ?? 0,
                    LastBackedUpFileCount = packageState?.LastBackedUpFileCount ?? 0,
                    IsDownloaded = isDownloaded,
                    CanApply = targetLooksValid,
                    NeedsGameDirSelection = !targetLooksValid
                });
            }

            snapshot.AvailableFixesCount = snapshot.Fixes.Count;
            snapshot.DownloadedFixesCount = downloadedCount;
            snapshot.ReadyToApplyCount = readyCount;
            snapshot.Banner = BuildBanner(snapshot.AvailableFixesCount, snapshot.ReadyToApplyCount, snapshot.LastError);
            snapshot.Diagnostics = BuildDiagnostics(snapshot);
            return snapshot;
        }

        private DownloadableFixesStatusCardModel BuildBanner(int fixesCount, int readyCount, string lastError)
        {
            if (string.IsNullOrWhiteSpace(_config.CatalogUrl))
            {
                return new DownloadableFixesStatusCardModel
                {
                    Title = "Configura la URL del catalogo",
                    Detail = "Este modulo ya puede consumir un manifest JSON remoto o local, pero todavia no se definio su origen.",
                    Tone = "warning"
                };
            }

            if (!string.IsNullOrWhiteSpace(lastError) && fixesCount == 0)
            {
                return new DownloadableFixesStatusCardModel
                {
                    Title = "No se pudo sincronizar el catalogo",
                    Detail = lastError,
                    Tone = "warning"
                };
            }

            if (fixesCount == 0)
            {
                return new DownloadableFixesStatusCardModel
                {
                    Title = "Catalogo sincronizado sin fixes",
                    Detail = "La conexion funciona, pero el manifest actual no publica paquetes descargables.",
                    Tone = "accent"
                };
            }

            if (readyCount > 0)
            {
                return new DownloadableFixesStatusCardModel
                {
                    Title = "Catalogo remoto listo para aplicar",
                    Detail = $"Hay {readyCount} fix(es) listos para usar porque ya cuentan con carpeta del juego valida y paquete cacheado.",
                    Tone = "success"
                };
            }

            return new DownloadableFixesStatusCardModel
            {
                Title = "Catalogo remoto sincronizado",
                Detail = "El launcher ya puede descargar y aplicar paquetes externos desde un manifest controlado por ti.",
                Tone = "accent"
            };
        }

        private List<DownloadableFixesStateItemModel> BuildDiagnostics(DownloadableFixesSnapshotModel snapshot)
        {
            var items = new List<DownloadableFixesStateItemModel>
            {
                new()
                {
                    Component = "Catalogo",
                    Status = string.IsNullOrWhiteSpace(_config.CatalogUrl) ? "Sin configurar" : "Configurado",
                    Detail = string.IsNullOrWhiteSpace(_config.CatalogUrl)
                        ? "Define una URL HTTP(S) o una ruta local al manifest JSON."
                        : _config.CatalogUrl,
                    Tone = string.IsNullOrWhiteSpace(_config.CatalogUrl) ? "warning" : "success"
                },
                new()
                {
                    Component = "Sincronizacion automatica",
                    Status = _config.AutoRefreshOnStartup ? "Activa" : "Desactivada",
                    Detail = _config.AutoRefreshOnStartup
                        ? "El launcher intentara refrescar el catalogo al iniciar si la URL esta configurada."
                        : "El catalogo solo se actualizara cuando el usuario lo solicite manualmente.",
                    Tone = _config.AutoRefreshOnStartup ? "accent" : "neutral"
                },
                new()
                {
                    Component = "Respaldos previos",
                    Status = _config.CreateBackupBeforeApply ? "Activos" : "Desactivados",
                    Detail = _config.CreateBackupBeforeApply
                        ? LauncherPaths.DownloadableFixesBackupsRoot
                        : "Los archivos del juego se sobrescribiran sin crear una copia previa.",
                    Tone = _config.CreateBackupBeforeApply ? "accent" : "warning"
                },
                new()
                {
                    Component = "Cache local",
                    Status = snapshot.DownloadedFixesCount > 0 ? $"{snapshot.DownloadedFixesCount} paquete(s)" : "Vacio",
                    Detail = snapshot.CacheRoot,
                    Tone = snapshot.DownloadedFixesCount > 0 ? "success" : "neutral"
                }
            };

            if (!string.IsNullOrWhiteSpace(snapshot.LastError))
            {
                items.Add(new DownloadableFixesStateItemModel
                {
                    Component = "Ultimo error",
                    Status = "Requiere revision",
                    Detail = snapshot.LastError,
                    Tone = "warning"
                });
            }

            if (snapshot.AvailableFixesCount == 0)
            {
                items.Add(new DownloadableFixesStateItemModel
                {
                    Component = "Contenido publicado",
                    Status = "Sin items",
                    Detail = "El catalogo actual no devuelve fixes, o todavia no se sincronizo ningun manifest valido.",
                    Tone = "warning"
                });
            }

            return items;
        }

        private DownloadableFixesCommandResult RefreshCatalogCore(bool isAutomatic = false)
        {
            string catalogUrl;
            lock (_sync)
            {
                ThrowIfDisposed();
                catalogUrl = _config.CatalogUrl;
            }

            if (string.IsNullOrWhiteSpace(catalogUrl))
            {
                const string errorMessage = "Configura una URL del catalogo antes de sincronizar.";
                lock (_sync)
                {
                    WriteLog("No se puede sincronizar el catalogo porque la URL esta vacia.", "WARN");
                    _state.LastError = errorMessage;
                    PersistState();
                }

                return new DownloadableFixesCommandResult("error", errorMessage);
            }

            try
            {
                var source = ResolveSourceLocation(catalogUrl);
                var catalogBytes = ReadBytesFromLocation(source, "catalogo");
                VerifyCatalogSignature(source, catalogBytes);
                var content = System.Text.Encoding.UTF8.GetString(catalogBytes);
                var catalog = JsonSerializer.Deserialize<DownloadableFixCatalogManifestModel>(content, _jsonOptions) ?? new DownloadableFixCatalogManifestModel();
                catalog = NormalizeCatalog(catalog);
                ValidateCatalog(catalog);

                lock (_sync)
                {
                    ThrowIfDisposed();
                    _catalog = catalog;
                    _state.LastRefreshAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    _state.CatalogVersion = string.IsNullOrWhiteSpace(catalog.Version) ? "Sin version" : catalog.Version;
                    _state.CatalogSource = source.SourceValue;
                    _state.LastError = string.Empty;

                    WriteJson(LauncherPaths.DownloadableFixesCatalogCacheFilePath, _catalog);
                    WriteLog(isAutomatic
                        ? $"Sincronizacion automatica completada. Se cargaron {_catalog.Fixes.Count} fix(es)."
                        : $"Catalogo sincronizado. Se cargaron {_catalog.Fixes.Count} fix(es).");
                    PersistState();
                }

                return new DownloadableFixesCommandResult("success", $"Catalogo sincronizado. {catalog.Fixes.Count} fix(es) disponibles.");
            }
            catch (Exception ex)
            {
                lock (_sync)
                {
                    if (!_disposed)
                    {
                        _state.LastError = ex.Message;
                        WriteLog($"No se pudo sincronizar el catalogo: {ex.Message}", "WARN");
                        PersistState();
                    }
                }

                return new DownloadableFixesCommandResult("error", $"No se pudo sincronizar el catalogo: {ex.Message}");
            }
        }

        private DownloadableFixesCommandResult ApplyFixCore(string fixId)
        {
            if (string.IsNullOrWhiteSpace(fixId))
            {
                return new DownloadableFixesCommandResult("error", "No se recibio el identificador del fix.");
            }

            var fix = _catalog.Fixes.FirstOrDefault(item => string.Equals(item.Id, fixId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (fix == null)
            {
                return new DownloadableFixesCommandResult("error", "El fix solicitado no existe en el catalogo actual.");
            }

            var steamLibraries = GetSteamLibraryPaths();
            var resolutionCache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            var resolvedGameDir = ResolveGameDirectory(fix, steamLibraries, resolutionCache);
            if (string.IsNullOrWhiteSpace(resolvedGameDir) || !Directory.Exists(resolvedGameDir))
            {
                WriteLog($"No se pudo resolver la carpeta del juego para {fix.Title}.", "WARN");
                return new DownloadableFixesCommandResult("error", "No se pudo detectar la carpeta del juego. Selecciona una ruta manual antes de aplicar.");
            }

            if (!ContainsRequiredPaths(resolvedGameDir, fix.RequiredRelativePaths))
            {
                WriteLog($"La carpeta seleccionada para {fix.Title} no coincide con los marcadores esperados.", "WARN");
                return new DownloadableFixesCommandResult("error", "La carpeta seleccionada no contiene los archivos esperados del juego.");
            }

            var packageState = GetOrCreatePackageState(fix.Id);
            var contentRoot = EnsurePackageContentReady(fix, packageState);
            var applySummary = ApplyPackageContent(fix, packageState, contentRoot, resolvedGameDir);

            packageState.Title = fix.Title;
            packageState.AppliedVersion = fix.Version;
            packageState.LastAppliedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            packageState.LastResolvedGameDir = resolvedGameDir;
            packageState.LastCopiedFileCount = applySummary.CopiedCount;
            packageState.LastBackedUpFileCount = applySummary.BackedUpCount;
            packageState.LastBackupDir = applySummary.BackupDirectory;

            _state.LastError = string.Empty;
            WriteLog($"Fix aplicado para {fix.GameName}: {fix.Title}. Copiados {applySummary.CopiedCount} archivo(s).");

            var message = _config.CreateBackupBeforeApply
                ? $"Fix aplicado. {applySummary.CopiedCount} archivo(s) copiados y {applySummary.BackedUpCount} respaldado(s)."
                : $"Fix aplicado. {applySummary.CopiedCount} archivo(s) copiados.";

            return new DownloadableFixesCommandResult("success", message);
        }

        private string EnsurePackageContentReady(DownloadableFixManifestItemModel fix, DownloadableFixPackageStateModel packageState)
        {
            var packageRoot = GetPackageVersionRoot(fix);
            var extractedRoot = Path.Combine(packageRoot, "content");
            var packageLocation = ResolveChildLocation(fix.DownloadUrl, _state.CatalogSource);

            if (IsRemoteHttpLocation(packageLocation) && string.IsNullOrWhiteSpace(fix.Sha256))
            {
                throw new InvalidOperationException($"El fix '{fix.Id}' descarga un paquete remoto y debe declarar Sha256.");
            }

            if (IsCurrentPackageReady(fix, packageState))
            {
                return GetPackageContentRoot(packageState.ExtractedDirectory);
            }

            Directory.CreateDirectory(packageRoot);
            if (Directory.Exists(extractedRoot))
            {
                Directory.Delete(extractedRoot, recursive: true);
            }

            if (packageLocation.IsLocalDirectory)
            {
                CopyDirectory(packageLocation.LocalPath!, extractedRoot);
                packageState.CachedPackagePath = string.Empty;
            }
            else
            {
                var packagePath = Path.Combine(packageRoot, "package.zip");
                DownloadPackageFile(packageLocation, packagePath, fix.Id);

                if (!string.IsNullOrWhiteSpace(fix.Sha256))
                {
                    VerifySha256(packagePath, fix.Sha256);
                }

                ExtractZipSafely(packagePath, extractedRoot);
                packageState.CachedPackagePath = packagePath;
            }

            packageState.Title = fix.Title;
            packageState.DownloadedVersion = fix.Version;
            packageState.DownloadedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            packageState.ExtractedDirectory = extractedRoot;

            WriteLog($"Paquete listo en cache para {fix.Title}.");
            return GetPackageContentRoot(extractedRoot);
        }

        private ApplySummary ApplyPackageContent(
            DownloadableFixManifestItemModel fix,
            DownloadableFixPackageStateModel packageState,
            string contentRoot,
            string resolvedGameDir)
        {
            if (!Directory.Exists(contentRoot))
            {
                throw new InvalidOperationException("El paquete descargado no contiene una carpeta utilizable.");
            }

            List<string> sourceFiles;
            try
            {
                sourceFiles = Directory.EnumerateFiles(contentRoot, "*", SearchOption.AllDirectories).ToList();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"No se pudieron enumerar los archivos del paquete: {ex.Message}");
            }

            if (sourceFiles.Count == 0)
            {
                throw new InvalidOperationException("El paquete descargado no contiene archivos para copiar.");
            }

            var gameRoot = Path.GetFullPath(resolvedGameDir);
            var destinationRoot = string.IsNullOrWhiteSpace(fix.InstallSubdirectory)
                ? gameRoot
                : CombineWithinRoot(gameRoot, fix.InstallSubdirectory);

            var summary = new ApplySummary();
            if (_config.CreateBackupBeforeApply)
            {
                summary.BackupDirectory = PrepareBackupRoot(fix.Id);
            }

            foreach (var sourceFile in sourceFiles)
            {
                var relativePath = Path.GetRelativePath(contentRoot, sourceFile);
                var destinationFile = CombineWithinRoot(destinationRoot, relativePath);
                var destinationDirectory = Path.GetDirectoryName(destinationFile);
                if (!string.IsNullOrWhiteSpace(destinationDirectory))
                {
                    Directory.CreateDirectory(destinationDirectory);
                }

                if (_config.CreateBackupBeforeApply && File.Exists(destinationFile))
                {
                    var backupFile = CombineWithinRoot(summary.BackupDirectory, relativePath);
                    var backupDirectory = Path.GetDirectoryName(backupFile);
                    if (!string.IsNullOrWhiteSpace(backupDirectory))
                    {
                        Directory.CreateDirectory(backupDirectory);
                    }

                    File.Copy(destinationFile, backupFile, overwrite: true);
                    summary.BackedUpCount++;
                }

                File.Copy(sourceFile, destinationFile, overwrite: true);
                summary.CopiedCount++;
            }

            return summary;
        }

        private static string PrepareBackupRoot(string fixId)
        {
            var root = Path.Combine(LauncherPaths.DownloadableFixesBackupsRoot, $"{SanitizePathSegment(fixId)}-latest");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }

            Directory.CreateDirectory(root);
            return root;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(3)
            };

            client.DefaultRequestHeaders.UserAgent.ParseAdd("OffgamerPC-Launcher/1.0");
            return client;
        }

        private static DownloadableFixCatalogManifestModel NormalizeCatalog(DownloadableFixCatalogManifestModel catalog)
        {
            catalog.CatalogName = catalog.CatalogName?.Trim() ?? string.Empty;
            catalog.Version = catalog.Version?.Trim() ?? string.Empty;
            catalog.GeneratedAt = catalog.GeneratedAt?.Trim() ?? string.Empty;
            catalog.Fixes ??= new List<DownloadableFixManifestItemModel>();

            foreach (var fix in catalog.Fixes)
            {
                fix.Id = fix.Id?.Trim() ?? string.Empty;
                fix.Title = fix.Title?.Trim() ?? string.Empty;
                fix.GameName = fix.GameName?.Trim() ?? string.Empty;
                fix.Category = string.IsNullOrWhiteSpace(fix.Category) ? "patch" : fix.Category.Trim();
                fix.Description = fix.Description?.Trim() ?? string.Empty;
                fix.Version = fix.Version?.Trim() ?? string.Empty;
                fix.SteamAppId = fix.SteamAppId?.Trim() ?? string.Empty;
                fix.DownloadUrl = fix.DownloadUrl?.Trim() ?? string.Empty;
                fix.Sha256 = NormalizeHash(fix.Sha256);
                fix.PackageFormat = string.IsNullOrWhiteSpace(fix.PackageFormat) ? "zip" : fix.PackageFormat.Trim().ToLowerInvariant();
                fix.InstallSubdirectory = NormalizeRelativePath(fix.InstallSubdirectory);
                fix.RequiredRelativePaths = (fix.RequiredRelativePaths ?? new List<string>())
                    .Select(NormalizeRelativePath)
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            return catalog;
        }

        private static void ValidateCatalog(DownloadableFixCatalogManifestModel catalog)
        {
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var fix in catalog.Fixes)
            {
                if (string.IsNullOrWhiteSpace(fix.Id))
                {
                    throw new InvalidOperationException("Uno de los fixes no define Id.");
                }

                if (!fix.Id.All(character => char.IsLetterOrDigit(character) || character is '-' or '_' or '.'))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' contiene caracteres no permitidos.");
                }

                if (!seenIds.Add(fix.Id))
                {
                    throw new InvalidOperationException($"El Id '{fix.Id}' esta repetido en el manifest.");
                }

                if (string.IsNullOrWhiteSpace(fix.Title))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' no define Title.");
                }

                if (string.IsNullOrWhiteSpace(fix.GameName))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' no define GameName.");
                }

                if (string.IsNullOrWhiteSpace(fix.Version))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' no define Version.");
                }

                if (string.IsNullOrWhiteSpace(fix.DownloadUrl))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' no define DownloadUrl.");
                }

                if (!string.IsNullOrWhiteSpace(fix.Sha256) && !IsValidSha256(fix.Sha256))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' define un Sha256 invalido.");
                }

                if (!string.Equals(fix.PackageFormat, "zip", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(fix.PackageFormat, "directory", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(fix.PackageFormat, "folder", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"El fix '{fix.Id}' usa un PackageFormat no soportado: {fix.PackageFormat}.");
                }
            }
        }

        private static Dictionary<string, string> NormalizeManualGameDirs(IDictionary<string, string>? source)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (source == null)
            {
                return result;
            }

            foreach (var pair in source)
            {
                var key = pair.Key?.Trim();
                var value = NormalizePathCandidate(pair.Value);
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                result[key] = value;
            }

            return result;
        }

        private static Dictionary<string, string> CloneManualGameDirs(IDictionary<string, string>? source)
        {
            return source == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(source, StringComparer.OrdinalIgnoreCase);
        }

        private static DownloadableFixesConfigModel CloneConfig(DownloadableFixesConfigModel config)
        {
            return new DownloadableFixesConfigModel
            {
                CatalogUrl = config.CatalogUrl,
                AutoRefreshOnStartup = config.AutoRefreshOnStartup,
                CreateBackupBeforeApply = config.CreateBackupBeforeApply,
                ManualGameDirs = CloneManualGameDirs(config.ManualGameDirs)
            };
        }

        private static List<DownloadableFixLogEntryModel> CloneLogs(IEnumerable<DownloadableFixLogEntryModel> logs)
        {
            return logs.Select(entry => new DownloadableFixLogEntryModel
            {
                Timestamp = entry.Timestamp,
                Level = entry.Level,
                Message = entry.Message
            }).ToList();
        }

        private DownloadableFixPackageStateModel? GetPackageState(string fixId)
        {
            return _state.Packages.FirstOrDefault(item => string.Equals(item.Id, fixId, StringComparison.OrdinalIgnoreCase));
        }

        private DownloadableFixPackageStateModel GetOrCreatePackageState(string fixId)
        {
            var existing = GetPackageState(fixId);
            if (existing != null)
            {
                return existing;
            }

            var created = new DownloadableFixPackageStateModel { Id = fixId.Trim() };
            _state.Packages.Add(created);
            return created;
        }

        private bool IsCurrentPackageReady(DownloadableFixManifestItemModel fix, DownloadableFixPackageStateModel? packageState)
        {
            return packageState != null &&
                   string.Equals(packageState.DownloadedVersion, fix.Version, StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(packageState.ExtractedDirectory) &&
                   Directory.Exists(packageState.ExtractedDirectory);
        }

        private string BuildAppliedStatus(
            DownloadableFixManifestItemModel fix,
            DownloadableFixPackageStateModel? packageState,
            string? resolvedGameDir,
            bool targetLooksValid,
            bool isDownloaded)
        {
            if (string.IsNullOrWhiteSpace(resolvedGameDir) || !Directory.Exists(resolvedGameDir))
            {
                return "Falta ruta";
            }

            if (!targetLooksValid)
            {
                return "Ruta no valida";
            }

            if (!isDownloaded)
            {
                return "Pendiente de descarga";
            }

            if (packageState != null &&
                string.Equals(packageState.AppliedVersion, fix.Version, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(NormalizePathCandidate(packageState.LastResolvedGameDir), NormalizePathCandidate(resolvedGameDir), StringComparison.OrdinalIgnoreCase))
            {
                return "Aplicado";
            }

            if (packageState != null &&
                TryEvaluateInstalledState(packageState.ExtractedDirectory, fix.InstallSubdirectory, resolvedGameDir))
            {
                return "Aplicado";
            }

            return "Listo para aplicar";
        }

        private static bool TryEvaluateInstalledState(string extractedDirectory, string installSubdirectory, string resolvedGameDir)
        {
            try
            {
                var contentRoot = GetPackageContentRoot(extractedDirectory);
                if (!Directory.Exists(contentRoot))
                {
                    return false;
                }

                var sourceFiles = Directory.EnumerateFiles(contentRoot, "*", SearchOption.AllDirectories).ToList();
                if (sourceFiles.Count == 0 || sourceFiles.Count > 96)
                {
                    return false;
                }

                long totalBytes = 0;
                foreach (var sourceFile in sourceFiles)
                {
                    totalBytes += new FileInfo(sourceFile).Length;
                    if (totalBytes > 157_286_400)
                    {
                        return false;
                    }
                }

                var destinationRoot = string.IsNullOrWhiteSpace(installSubdirectory)
                    ? Path.GetFullPath(resolvedGameDir)
                    : CombineWithinRoot(resolvedGameDir, installSubdirectory);

                foreach (var sourceFile in sourceFiles)
                {
                    var relativePath = Path.GetRelativePath(contentRoot, sourceFile);
                    var destinationFile = CombineWithinRoot(destinationRoot, relativePath);
                    if (!File.Exists(destinationFile) || !FilesMatch(sourceFile, destinationFile))
                    {
                        return false;
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool FilesMatch(string sourcePath, string destinationPath)
        {
            var sourceInfo = new FileInfo(sourcePath);
            var destinationInfo = new FileInfo(destinationPath);
            if (!sourceInfo.Exists || !destinationInfo.Exists || sourceInfo.Length != destinationInfo.Length)
            {
                return false;
            }

            const int bufferSize = 81_920;
            var leftBuffer = new byte[bufferSize];
            var rightBuffer = new byte[bufferSize];

            using var leftStream = File.OpenRead(sourcePath);
            using var rightStream = File.OpenRead(destinationPath);

            while (true)
            {
                var leftRead = leftStream.Read(leftBuffer, 0, leftBuffer.Length);
                var rightRead = rightStream.Read(rightBuffer, 0, rightBuffer.Length);

                if (leftRead != rightRead)
                {
                    return false;
                }

                if (leftRead == 0)
                {
                    return true;
                }

                for (var index = 0; index < leftRead; index++)
                {
                    if (leftBuffer[index] != rightBuffer[index])
                    {
                        return false;
                    }
                }
            }
        }

        private string? GetManualGameDirectory(string fixId)
        {
            if (_config.ManualGameDirs == null)
            {
                return null;
            }

            return _config.ManualGameDirs.TryGetValue(fixId, out var path)
                ? NormalizePathCandidate(path)
                : null;
        }

        private string? ResolveGameDirectory(
            DownloadableFixManifestItemModel fix,
            IReadOnlyList<string> steamLibraries,
            IDictionary<string, string?> resolutionCache)
        {
            var manualPath = GetManualGameDirectory(fix.Id);
            if (!string.IsNullOrWhiteSpace(manualPath) && Directory.Exists(manualPath))
            {
                return manualPath;
            }

            if (string.IsNullOrWhiteSpace(fix.SteamAppId))
            {
                return null;
            }

            if (resolutionCache.TryGetValue(fix.SteamAppId, out var cached))
            {
                return cached;
            }

            var resolved = TryResolveSteamGameDirectory(fix.SteamAppId, steamLibraries);
            resolutionCache[fix.SteamAppId] = resolved;
            return resolved;
        }

        private static IReadOnlyList<string> GetSteamLibraryPaths()
        {
            var steamPath = TryResolveSteamPath();
            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
            {
                return Array.Empty<string>();
            }

            var libraries = new List<string> { steamPath };
            var libraryFoldersPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libraryFoldersPath))
            {
                return libraries;
            }

            try
            {
                var vdfText = File.ReadAllText(libraryFoldersPath);
                var vdf = VdfConvert.Deserialize(vdfText);
                foreach (var child in vdf.Value.Children())
                {
                    if (child is not VProperty property || property.Value is not VObject folderObject)
                    {
                        continue;
                    }

                    var pathValue = GetVdfValue(folderObject, "path");
                    if (string.IsNullOrWhiteSpace(pathValue))
                    {
                        continue;
                    }

                    pathValue = pathValue.Replace("\\\\", "\\");
                    if (!libraries.Contains(pathValue, StringComparer.OrdinalIgnoreCase))
                    {
                        libraries.Add(pathValue);
                    }
                }
            }
            catch
            {
                // Si falla la lectura del archivo vdf se mantiene solo la biblioteca principal.
            }

            return libraries;
        }

        private static string? TryResolveSteamGameDirectory(string steamAppId, IReadOnlyList<string> steamLibraries)
        {
            if (steamLibraries.Count == 0 || string.IsNullOrWhiteSpace(steamAppId))
            {
                return null;
            }

            foreach (var library in steamLibraries)
            {
                var manifestPath = Path.Combine(library, "steamapps", $"appmanifest_{steamAppId}.acf");
                if (!File.Exists(manifestPath))
                {
                    continue;
                }

                try
                {
                    var manifestText = File.ReadAllText(manifestPath);
                    var manifest = VdfConvert.Deserialize(manifestText);
                    if (manifest.Value is not VObject appState)
                    {
                        continue;
                    }

                    var installDir = GetVdfValue(appState, "installdir", "InstallDir");
                    if (string.IsNullOrWhiteSpace(installDir))
                    {
                        continue;
                    }

                    var installPath = Path.Combine(library, "steamapps", "common", installDir);
                    if (Directory.Exists(installPath))
                    {
                        return NormalizePathCandidate(installPath);
                    }
                }
                catch
                {
                    // Si un manifest puntual esta corrupto, se intenta con la siguiente biblioteca.
                }
            }

            return null;
        }

        private static string GetVdfValue(VObject obj, params string[] possibleKeys)
        {
            foreach (var key in possibleKeys)
            {
                var property = obj.Children().OfType<VProperty>().FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));
                if (property != null && property.Value is VValue value && value.Value != null)
                {
                    return value.ToString() ?? string.Empty;
                }
            }

            return string.Empty;
        }

        private static string? TryResolveSteamPath()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                return NormalizePathCandidate(key?.GetValue("SteamPath")?.ToString());
            }
            catch
            {
                return null;
            }
        }

        private static bool ContainsRequiredPaths(string rootPath, IReadOnlyCollection<string> requiredRelativePaths)
        {
            if (requiredRelativePaths.Count == 0)
            {
                return true;
            }

            foreach (var relativePath in requiredRelativePaths)
            {
                var candidate = CombineWithinRoot(rootPath, relativePath);
                if (!File.Exists(candidate) && !Directory.Exists(candidate))
                {
                    return false;
                }
            }

            return true;
        }

        private static string GetPackageContentRoot(string extractedRoot)
        {
            if (!Directory.Exists(extractedRoot))
            {
                return extractedRoot;
            }

            var filesAtRoot = Directory.EnumerateFiles(extractedRoot, "*", SearchOption.TopDirectoryOnly).Any();
            var directoriesAtRoot = Directory.EnumerateDirectories(extractedRoot, "*", SearchOption.TopDirectoryOnly).ToList();

            if (!filesAtRoot && directoriesAtRoot.Count == 1)
            {
                return directoriesAtRoot[0];
            }

            return extractedRoot;
        }

        private string GetPackageVersionRoot(DownloadableFixManifestItemModel fix)
        {
            return Path.Combine(
                LauncherPaths.DownloadableFixesPackagesRoot,
                SanitizePathSegment(fix.Id),
                SanitizePathSegment(fix.Version));
        }

        private void DownloadPackageFile(ResolvedLocation location, string destinationPath, string fixId)
        {
            var destinationDirectory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
            }

            if (!string.IsNullOrWhiteSpace(location.LocalPath) && !File.Exists(location.LocalPath))
            {
                throw new FileNotFoundException("No se encontro el paquete indicado por el manifest.", location.LocalPath);
            }

            if (location.IsLocalFile)
            {
                var localLength = new FileInfo(location.LocalPath!).Length;
                if (localLength > MaxRemotePackageBytes)
                {
                    throw new InvalidOperationException("El paquete local supera el tamano maximo permitido.");
                }

                File.Copy(location.LocalPath!, destinationPath, overwrite: true);
                return;
            }

            using var response = SharedHttpClient.GetAsync(location.Uri!, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            if (totalBytes > MaxRemotePackageBytes)
            {
                throw new InvalidOperationException("El paquete remoto supera el tamano maximo permitido.");
            }

            var canReportProgress = totalBytes != -1L && DownloadProgressChanged != null;

            using var input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
            using var output = File.Create(destinationPath);

            if (!canReportProgress)
            {
                input.CopyTo(output);
                if (output.Length > MaxRemotePackageBytes)
                {
                    throw new InvalidOperationException("El paquete remoto supera el tamano maximo permitido.");
                }
                return;
            }

            var buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;
            var lastReportTime = DateTime.MinValue;

            while ((bytesRead = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, bytesRead);
                totalRead += bytesRead;
                if (totalRead > MaxRemotePackageBytes)
                {
                    throw new InvalidOperationException("El paquete remoto supera el tamano maximo permitido.");
                }

                var now = DateTime.UtcNow;
                if ((now - lastReportTime).TotalMilliseconds >= 100)
                {
                    var progressPercentage = (int)((double)totalRead / totalBytes * 100);
                    DownloadProgressChanged?.Invoke(this, new DownloadProgressEventArgs(fixId, progressPercentage, totalRead, totalBytes));
                    lastReportTime = now;
                }
            }

            DownloadProgressChanged?.Invoke(this, new DownloadProgressEventArgs(fixId, 100, totalRead, totalBytes));
        }

        private static void ExtractZipSafely(string zipPath, string destinationRoot)
        {
            Directory.CreateDirectory(destinationRoot);
            var fullDestinationRoot = EnsureTrailingSeparator(Path.GetFullPath(destinationRoot));

            using var archive = ZipFile.OpenRead(zipPath);
            var entryCount = 0;
            long totalUncompressedBytes = 0;

            foreach (var entry in archive.Entries)
            {
                entryCount++;
                if (entryCount > MaxZipEntries)
                {
                    throw new InvalidOperationException("El paquete contiene demasiados archivos.");
                }

                totalUncompressedBytes += entry.Length;
                if (totalUncompressedBytes > MaxExtractedPackageBytes)
                {
                    throw new InvalidOperationException("El paquete supera el tamano maximo descomprimido permitido.");
                }

                if (entry.CompressedLength > 0 &&
                    entry.Length / Math.Max(1, entry.CompressedLength) > MaxZipCompressionRatio)
                {
                    throw new InvalidOperationException("El paquete excede el ratio de compresion permitido.");
                }

                var normalizedEntryPath = entry.FullName.Replace('/', '\\');
                if (string.IsNullOrWhiteSpace(normalizedEntryPath))
                {
                    continue;
                }

                var destinationPath = Path.GetFullPath(Path.Combine(destinationRoot, normalizedEntryPath));
                if (!destinationPath.StartsWith(fullDestinationRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("El paquete contiene rutas fuera del directorio de extraccion.");
                }

                if (normalizedEntryPath.EndsWith("\\", StringComparison.Ordinal))
                {
                    Directory.CreateDirectory(destinationPath);
                    continue;
                }

                var destinationDirectory = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrWhiteSpace(destinationDirectory))
                {
                    Directory.CreateDirectory(destinationDirectory);
                }

                entry.ExtractToFile(destinationPath, overwrite: true);
            }
        }

        private static void VerifySha256(string filePath, string expectedHash)
        {
            using var stream = File.OpenRead(filePath);
            using var sha256 = SHA256.Create();
            var actualHash = Convert.ToHexString(sha256.ComputeHash(stream));

            if (!string.Equals(actualHash, NormalizeHash(expectedHash), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("El hash SHA-256 del paquete no coincide con el manifest.");
            }
        }

        private static byte[] ReadBytesFromLocation(ResolvedLocation location, string label)
        {
            if (!string.IsNullOrWhiteSpace(location.LocalPath) && !File.Exists(location.LocalPath))
            {
                throw new FileNotFoundException($"No se encontro el archivo de {label}.", location.LocalPath);
            }

            if (location.IsLocalFile)
            {
                return File.ReadAllBytes(location.LocalPath!);
            }

            if (location.IsLocalDirectory)
            {
                throw new InvalidOperationException($"La ubicacion de {label} debe apuntar a un archivo, no a una carpeta.");
            }

            return SharedHttpClient.GetByteArrayAsync(location.Uri!).GetAwaiter().GetResult();
        }

        private static void VerifyCatalogSignature(ResolvedLocation catalogLocation, byte[] catalogBytes)
        {
            var signatureLocation = ResolveSignatureLocation(catalogLocation);
            var signatureBytes = ReadBytesFromLocation(signatureLocation, "firma del catalogo");
            var signatureJson = System.Text.Encoding.UTF8.GetString(signatureBytes);
            var signature = JsonSerializer.Deserialize<CatalogSignatureModel>(signatureJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? throw new InvalidOperationException("La firma del catalogo no tiene formato valido.");

            if (!string.Equals(signature.Algorithm, RequiredSignatureAlgorithm, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("La firma del catalogo usa un algoritmo no soportado.");
            }

            if (!string.Equals(signature.KeyId, RequiredSignatureKeyId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("La firma del catalogo usa una clave no reconocida.");
            }

            byte[] rawSignature;
            try
            {
                rawSignature = Convert.FromBase64String(signature.Signature);
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException("La firma del catalogo no esta codificada en Base64.", ex);
            }

            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(TrustedCatalogPublicKeyBase64), out _);
            if (!ecdsa.VerifyData(catalogBytes, rawSignature, HashAlgorithmName.SHA256))
            {
                throw new InvalidOperationException("La firma del catalogo no coincide con el contenido descargado.");
            }
        }

        private static ResolvedLocation ResolveSignatureLocation(ResolvedLocation catalogLocation)
        {
            if (catalogLocation.Uri != null)
            {
                var signatureUri = new Uri(catalogLocation.Uri.ToString() + CatalogSignatureExtension);
                return new ResolvedLocation(signatureUri.ToString(), null, signatureUri);
            }

            var signaturePath = catalogLocation.SourceValue + CatalogSignatureExtension;
            return new ResolvedLocation(signaturePath, signaturePath, null);
        }

        private static ResolvedLocation ResolveSourceLocation(string source)
        {
            var normalized = NormalizeLocationCandidate(source);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new InvalidOperationException("La ruta del catalogo esta vacia.");
            }

            if (TryCreateSupportedAbsoluteUri(normalized, out var uri))
            {
                if (uri.Scheme == Uri.UriSchemeFile)
                {
                    var localPath = Path.GetFullPath(uri.LocalPath);
                    return new ResolvedLocation(localPath, localPath, null);
                }

                return new ResolvedLocation(uri.ToString(), null, uri);
            }

            var fullPath = Path.GetFullPath(normalized);
            return new ResolvedLocation(fullPath, fullPath, null);
        }

        private static ResolvedLocation ResolveChildLocation(string candidate, string? catalogSource)
        {
            var normalized = NormalizeLocationCandidate(candidate);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new InvalidOperationException("El manifest contiene un DownloadUrl vacio.");
            }

            if (TryCreateSupportedAbsoluteUri(normalized, out var absoluteUri))
            {
                if (absoluteUri.Scheme == Uri.UriSchemeFile)
                {
                    var localPath = Path.GetFullPath(absoluteUri.LocalPath);
                    return new ResolvedLocation(localPath, localPath, null);
                }

                return new ResolvedLocation(absoluteUri.ToString(), null, absoluteUri);
            }

            if (Path.IsPathRooted(normalized))
            {
                var fullPath = Path.GetFullPath(normalized);
                return new ResolvedLocation(fullPath, fullPath, null);
            }

            if (string.IsNullOrWhiteSpace(catalogSource))
            {
                var fullPath = Path.GetFullPath(normalized);
                return new ResolvedLocation(fullPath, fullPath, null);
            }

            if (TryCreateSupportedAbsoluteUri(catalogSource, out var catalogUri))
            {
                if (catalogUri.Scheme == Uri.UriSchemeFile)
                {
                    var baseDirectory = Path.GetDirectoryName(catalogUri.LocalPath) ?? AppContext.BaseDirectory;
                    var resolvedPath = Path.GetFullPath(Path.Combine(baseDirectory, normalized));
                    return new ResolvedLocation(resolvedPath, resolvedPath, null);
                }

                var resolvedUri = new Uri(catalogUri, normalized);
                return new ResolvedLocation(resolvedUri.ToString(), null, resolvedUri);
            }

            var directoryPath = Path.GetDirectoryName(catalogSource) ?? AppContext.BaseDirectory;
            var combinedPath = Path.GetFullPath(Path.Combine(directoryPath, normalized));
            return new ResolvedLocation(combinedPath, combinedPath, null);
        }

        private static bool TryCreateSupportedAbsoluteUri(string candidate, out Uri uri)
        {
            var created = Uri.TryCreate(candidate, UriKind.Absolute, out uri!);
            if (!created || uri == null)
            {
                return false;
            }

            if (uri.Scheme == Uri.UriSchemeHttp)
            {
                throw new InvalidOperationException("Las fuentes remotas deben usar HTTPS.");
            }

            return uri.Scheme == Uri.UriSchemeHttps ||
                   uri.Scheme == Uri.UriSchemeFile;
        }

        private static void CopyDirectory(string sourceRoot, string destinationRoot)
        {
            if (!Directory.Exists(sourceRoot))
            {
                throw new DirectoryNotFoundException($"No se encontro la carpeta fuente: {sourceRoot}");
            }

            Directory.CreateDirectory(destinationRoot);

            foreach (var directory in Directory.EnumerateDirectories(sourceRoot, "*", SearchOption.AllDirectories))
            {
                var relativePath = Path.GetRelativePath(sourceRoot, directory);
                Directory.CreateDirectory(CombineWithinRoot(destinationRoot, relativePath));
            }

            foreach (var file in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
            {
                var relativePath = Path.GetRelativePath(sourceRoot, file);
                var destinationFile = CombineWithinRoot(destinationRoot, relativePath);
                var destinationDirectory = Path.GetDirectoryName(destinationFile);
                if (!string.IsNullOrWhiteSpace(destinationDirectory))
                {
                    Directory.CreateDirectory(destinationDirectory);
                }

                File.Copy(file, destinationFile, overwrite: true);
            }
        }

        private static string EnsureTrailingSeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar)
                ? path
                : path + Path.DirectorySeparatorChar;
        }

        private static string CombineWithinRoot(string rootPath, string relativePath)
        {
            var normalizedRelativePath = NormalizeRelativePath(relativePath);
            var fullRoot = EnsureTrailingSeparator(Path.GetFullPath(rootPath));
            var combined = Path.GetFullPath(Path.Combine(rootPath, normalizedRelativePath));

            if (!combined.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(combined.TrimEnd(Path.DirectorySeparatorChar), fullRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Se detecto una ruta relativa fuera del directorio permitido.");
            }

            return combined;
        }

        private static string NormalizeHash(string? hash)
        {
            return (hash ?? string.Empty).Replace(" ", string.Empty).Trim();
        }

        private static bool IsValidSha256(string hash)
        {
            var normalized = NormalizeHash(hash);
            return normalized.Length == 64 && normalized.All(Uri.IsHexDigit);
        }

        private static bool IsRemoteHttpLocation(ResolvedLocation location)
        {
            return location.Uri != null &&
                   (string.Equals(location.Uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(location.Uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeRelativePath(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return string.Empty;
            }

            var normalized = relativePath.Trim().Replace('/', '\\').TrimStart('\\');
            while (normalized.Contains("\\\\", StringComparison.Ordinal))
            {
                normalized = normalized.Replace("\\\\", "\\", StringComparison.Ordinal);
            }

            return normalized.Trim();
        }

        private static string? NormalizePathCandidate(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return null;
            }

            var normalized = Environment.ExpandEnvironmentVariables(candidate.Trim().Trim('"')).Replace('/', '\\');
            if (normalized.Length > 3)
            {
                normalized = normalized.TrimEnd('\\');
            }

            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }

        private static string? NormalizeLocationCandidate(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return null;
            }

            return candidate.Trim().Trim('"');
        }

        private static string SanitizePathSegment(string value)
        {
            var invalidCharacters = Path.GetInvalidFileNameChars();
            var sanitized = new string(value.Select(character => invalidCharacters.Contains(character) ? '_' : character).ToArray());
            return string.IsNullOrWhiteSpace(sanitized) ? "item" : sanitized;
        }

        private T? ReadJson<T>(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return default;
                }

                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), _jsonOptions);
            }
            catch
            {
                return default;
            }
        }

        private void WriteJson<T>(string path, T value)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(value, _jsonOptions));
        }

        private void WriteLog(string message, string level = "INFO")
        {
            _state.Logs.Add(new DownloadableFixLogEntryModel
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                Level = level,
                Message = message ?? string.Empty
            });

            if (_state.Logs.Count > MaxLogEntries)
            {
                _state.Logs.RemoveRange(0, _state.Logs.Count - MaxLogEntries);
            }
        }

        private void PersistState()
        {
            WriteJson(LauncherPaths.DownloadableFixesStateFilePath, _state);
        }

        private void RaiseStateChanged()
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private sealed class ResolvedLocation
        {
            public ResolvedLocation(string sourceValue, string? localPath, Uri? uri)
            {
                SourceValue = sourceValue;
                LocalPath = localPath;
                Uri = uri;
            }

            public string SourceValue { get; }

            public string? LocalPath { get; }

            public Uri? Uri { get; }

            public bool IsLocalFile => !string.IsNullOrWhiteSpace(LocalPath) && File.Exists(LocalPath);

            public bool IsLocalDirectory => !string.IsNullOrWhiteSpace(LocalPath) && Directory.Exists(LocalPath);
        }

        private sealed class CatalogSignatureModel
        {
            public string Algorithm { get; set; } = string.Empty;

            public string KeyId { get; set; } = string.Empty;

            public string Signature { get; set; } = string.Empty;
        }

        private sealed class ApplySummary
        {
            public int CopiedCount { get; set; }

            public int BackedUpCount { get; set; }

            public string BackupDirectory { get; set; } = string.Empty;
        }
    }
}
