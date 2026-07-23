using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OffgamerPC_LAUNCH.Services;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Models;

namespace OffgamerPC_LAUNCH.Solutions.Rd2Solution.Services
{
    /// <summary>
    /// Copia el paquete integrado de RD2 sobre la instalacion del juego y opcionalmente respalda los archivos reemplazados.
    /// </summary>
    public sealed class Rd2SolutionService : IRd2SolutionService
    {
        private const int MaxLogEntries = 120;

        private readonly object _sync = new();
        private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        private Rd2SolutionConfigModel _config;
        private Rd2SolutionStateModel _state;
        private bool _disposed;

        /// <summary>
        /// Inicializa el modulo RD2 cargando configuracion y estado persistidos.
        /// </summary>
        public Rd2SolutionService()
        {
            LauncherPaths.EnsureDirectories();
            _config = LoadConfig();
            _state = LoadState();
            WriteLog("Modulo RD2 inicializado.");
            PersistState();
        }

        /// <summary>
        /// Se dispara cuando cambia el estado del modulo y la UI debe refrescar.
        /// </summary>
        public event EventHandler? StateChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo RD2.
        /// </summary>
        /// <returns>Snapshot listo para el frontend.</returns>
        public Rd2SolutionSnapshotModel GetSnapshot()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                return BuildSnapshot();
            }
        }

        /// <summary>
        /// Copia los archivos empaquetados sobre la carpeta del juego.
        /// </summary>
        /// <param name="gameDirOverride">Ruta opcional para sobrescribir temporalmente la configuracion.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public Rd2SolutionCommandResult ApplyFiles(string? gameDirOverride = null)
        {
            Rd2SolutionCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();
                result = ApplyFilesCore(gameDirOverride);
                PersistState();
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Guarda la configuracion editable del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public Rd2SolutionCommandResult SaveConfiguration(Rd2SolutionConfigModel config)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                var normalizedGameDir = NormalizePathCandidate(config?.GameDir);
                if (!string.IsNullOrWhiteSpace(normalizedGameDir) && !Directory.Exists(normalizedGameDir))
                {
                    return new Rd2SolutionCommandResult("error", "La carpeta del juego no existe.");
                }

                _config = new Rd2SolutionConfigModel
                {
                    GameDir = normalizedGameDir ?? string.Empty,
                    CreateBackup = config?.CreateBackup ?? true
                };

                WriteJson(LauncherPaths.Rd2SolutionConfigFilePath, _config);
                WriteLog("Configuracion de RD2 guardada.");
                PersistState();
            }

            RaiseStateChanged();
            return new Rd2SolutionCommandResult("success", "Configuracion guardada.");
        }

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public Rd2SolutionCommandResult ResetConfiguration()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                _config = new Rd2SolutionConfigModel();
                WriteJson(LauncherPaths.Rd2SolutionConfigFilePath, _config);
                WriteLog("Configuracion de RD2 restaurada.");
                PersistState();
            }

            RaiseStateChanged();
            return new Rd2SolutionCommandResult("success", "Configuracion restaurada.");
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

        private Rd2SolutionConfigModel LoadConfig()
        {
            var config = ReadJson<Rd2SolutionConfigModel>(LauncherPaths.Rd2SolutionConfigFilePath) ?? new Rd2SolutionConfigModel();
            config.GameDir = NormalizePathCandidate(config.GameDir) ?? string.Empty;

            if (!File.Exists(LauncherPaths.Rd2SolutionConfigFilePath))
            {
                WriteJson(LauncherPaths.Rd2SolutionConfigFilePath, config);
            }

            return config;
        }

        private Rd2SolutionStateModel LoadState()
        {
            var state = ReadJson<Rd2SolutionStateModel>(LauncherPaths.Rd2SolutionStateFilePath) ?? new Rd2SolutionStateModel();
            state.Logs ??= new List<Rd2SolutionLogEntryModel>();
            state.LastResolvedGameDir = NormalizePathCandidate(state.LastResolvedGameDir) ?? string.Empty;
            state.LastBackupDir = NormalizePathCandidate(state.LastBackupDir) ?? string.Empty;

            if (!File.Exists(LauncherPaths.Rd2SolutionStateFilePath))
            {
                WriteJson(LauncherPaths.Rd2SolutionStateFilePath, state);
            }

            return state;
        }

        private Rd2SolutionSnapshotModel BuildSnapshot()
        {
            var packagedSourceDir = GetPackagedSourceDir();
            var packagedFilesCount = CountFiles(packagedSourceDir);
            var configuredGameDir = NormalizePathCandidate(_config.GameDir) ?? string.Empty;
            var gameDirExists = !string.IsNullOrWhiteSpace(configuredGameDir) && Directory.Exists(configuredGameDir);

            return new Rd2SolutionSnapshotModel
            {
                Config = CloneConfig(_config),
                Banner = BuildBanner(packagedFilesCount, gameDirExists),
                LastAppliedAt = string.IsNullOrWhiteSpace(_state.LastAppliedAt) ? "Nunca" : _state.LastAppliedAt,
                PackagedSourceDir = Directory.Exists(packagedSourceDir) ? packagedSourceDir : "No disponible",
                PackagedFilesCount = packagedFilesCount,
                ResolvedGameDir = gameDirExists ? configuredGameDir : "No detectado",
                BackupStatus = BuildBackupStatus(),
                CanApply = packagedFilesCount > 0,
                StateRows = BuildStateRows(packagedSourceDir, packagedFilesCount, configuredGameDir, gameDirExists),
                Diagnostics = BuildDiagnostics(packagedFilesCount, configuredGameDir, gameDirExists),
                Logs = CloneLogs(_state.Logs)
            };
        }

        private Rd2SolutionCommandResult ApplyFilesCore(string? gameDirOverride)
        {
            var packagedSourceDir = GetPackagedSourceDir();
            if (!Directory.Exists(packagedSourceDir))
            {
                WriteLog("No se encontro la carpeta integrada de RD2 dentro del launcher.", "WARN");
                return new Rd2SolutionCommandResult("error", "No se encontro la carpeta integrada de RD2 dentro del launcher.");
            }

            List<string> sourceFiles;
            try
            {
                sourceFiles = Directory.EnumerateFiles(packagedSourceDir, "*", SearchOption.AllDirectories).ToList();
            }
            catch (Exception ex)
            {
                WriteLog($"No se pudo leer el paquete integrado de RD2: {ex.Message}", "WARN");
                return new Rd2SolutionCommandResult("error", "No se pudo leer el paquete integrado de RD2.");
            }

            if (sourceFiles.Count == 0)
            {
                WriteLog("La carpeta integrada de RD2 no contiene archivos para aplicar.", "WARN");
                return new Rd2SolutionCommandResult("error", "La carpeta integrada de RD2 no contiene archivos para aplicar.");
            }

            var resolvedGameDir = NormalizePathCandidate(gameDirOverride) ?? NormalizePathCandidate(_config.GameDir);
            if (string.IsNullOrWhiteSpace(resolvedGameDir) || !Directory.Exists(resolvedGameDir))
            {
                WriteLog("No se pudo resolver la carpeta del juego para RD2.", "WARN");
                return new Rd2SolutionCommandResult("error", "No se encontro la carpeta del juego. Detectala o selecciona una ruta valida.");
            }

            var sourceRoot = Path.GetFullPath(packagedSourceDir);
            var gameRoot = Path.GetFullPath(resolvedGameDir);
            if (string.Equals(sourceRoot.TrimEnd('\\'), gameRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                WriteLog("La carpeta integrada y la carpeta del juego no pueden ser la misma.", "WARN");
                return new Rd2SolutionCommandResult("error", "La carpeta integrada y la carpeta del juego no pueden ser la misma.");
            }

            WriteLog($"Aplicando paquete integrado de RD2 sobre {gameRoot}...");

            var copiedCount = 0;
            var backedUpCount = 0;

            if (_config.CreateBackup)
            {
                PrepareBackupRoot();
            }

            foreach (var sourceFile in sourceFiles)
            {
                var relativePath = Path.GetRelativePath(sourceRoot, sourceFile);
                var destinationFile = Path.Combine(gameRoot, relativePath);
                var destinationDirectory = Path.GetDirectoryName(destinationFile);
                if (!string.IsNullOrWhiteSpace(destinationDirectory))
                {
                    Directory.CreateDirectory(destinationDirectory);
                }

                if (_config.CreateBackup && File.Exists(destinationFile))
                {
                    // El backup conserva exactamente la misma estructura relativa del paquete para que el usuario
                    // pueda inspeccionar o restaurar manualmente que archivo original fue sustituido.
                    var backupFile = Path.Combine(LauncherPaths.Rd2SolutionBackupRoot, relativePath);
                    var backupDirectory = Path.GetDirectoryName(backupFile);
                    if (!string.IsNullOrWhiteSpace(backupDirectory))
                    {
                        Directory.CreateDirectory(backupDirectory);
                    }

                    File.Copy(destinationFile, backupFile, overwrite: true);
                    backedUpCount++;
                }

                File.Copy(sourceFile, destinationFile, overwrite: true);
                copiedCount++;
            }

            _state.LastAppliedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            _state.LastResolvedGameDir = gameRoot;
            _state.LastCopiedFileCount = copiedCount;
            _state.LastBackedUpFileCount = backedUpCount;
            _state.LastBackupDir = _config.CreateBackup ? LauncherPaths.Rd2SolutionBackupRoot : string.Empty;

            WriteLog($"Se copiaron {copiedCount} archivo(s) del paquete integrado.");
            if (_config.CreateBackup)
            {
                WriteLog($"Se respaldaron {backedUpCount} archivo(s) reemplazados.");
            }

            var message = _config.CreateBackup
                ? $"Solucion aplicada. {copiedCount} archivo(s) copiados y {backedUpCount} respaldado(s)."
                : $"Solucion aplicada. {copiedCount} archivo(s) copiados.";

            return new Rd2SolutionCommandResult("success", message);
        }

        private static Rd2SolutionStatusCardModel BuildBanner(int packagedFilesCount, bool gameDirExists)
        {
            if (packagedFilesCount == 0)
            {
                return new Rd2SolutionStatusCardModel
                {
                    Title = "Falta el paquete integrado de RD2",
                    Detail = "La carpeta externa no llego al output del launcher. Revisa el contenido empaquetado.",
                    Tone = "warning"
                };
            }

            if (!gameDirExists)
            {
                return new Rd2SolutionStatusCardModel
                {
                    Title = "Paquete listo, falta la ruta del juego",
                    Detail = "El launcher ya incluye los archivos de RD2. Detecta o selecciona la carpeta del juego para aplicarlos.",
                    Tone = "warning"
                };
            }

            return new Rd2SolutionStatusCardModel
            {
                Title = "Paquete integrado listo para aplicar",
                Detail = "El launcher puede copiar los archivos empaquetados directamente sobre la instalacion de RD2.",
                Tone = "accent"
            };
        }

        private string BuildBackupStatus()
        {
            if (!_config.CreateBackup)
            {
                return "Desactivado";
            }

            if (_state.LastBackedUpFileCount > 0 && !string.IsNullOrWhiteSpace(_state.LastBackupDir))
            {
                return $"{_state.LastBackedUpFileCount} archivo(s)";
            }

            return "Activo";
        }

        private List<Rd2SolutionStateItemModel> BuildStateRows(string packagedSourceDir, int packagedFilesCount, string configuredGameDir, bool gameDirExists)
        {
            return new List<Rd2SolutionStateItemModel>
            {
                new()
                {
                    Component = "Paquete integrado",
                    Status = packagedFilesCount > 0 ? "Disponible" : "No disponible",
                    Detail = packagedFilesCount > 0
                        ? $"{packagedSourceDir} ({packagedFilesCount} archivo(s))"
                        : "No se encontro contenido integrado dentro del launcher.",
                    Tone = packagedFilesCount > 0 ? "success" : "warning"
                },
                new()
                {
                    Component = "Carpeta del juego",
                    Status = gameDirExists ? "Lista" : "Pendiente",
                    Detail = gameDirExists
                        ? configuredGameDir
                        : string.IsNullOrWhiteSpace(configuredGameDir)
                            ? "Detecta la instalacion o selecciona una ruta manual."
                            : $"{configuredGameDir} no existe en este equipo.",
                    Tone = gameDirExists ? "success" : "warning"
                },
                new()
                {
                    Component = "Respaldo previo",
                    Status = _config.CreateBackup ? "Activo" : "Desactivado",
                    Detail = _config.CreateBackup
                        ? string.IsNullOrWhiteSpace(_state.LastBackupDir)
                            ? LauncherPaths.Rd2SolutionBackupRoot
                            : $"{_state.LastBackupDir} ({_state.LastBackedUpFileCount} archivo(s) en la ultima ejecucion)"
                        : "El launcher sobrescribira archivos sin guardar copia previa.",
                    Tone = _config.CreateBackup ? "accent" : "neutral"
                },
                new()
                {
                    Component = "Ultima copia",
                    Status = _state.LastCopiedFileCount > 0 ? $"{_state.LastCopiedFileCount} archivo(s)" : "Sin ejecutar",
                    Detail = string.IsNullOrWhiteSpace(_state.LastAppliedAt)
                        ? "Todavia no se ha aplicado la solucion desde este launcher."
                        : $"Ultima aplicacion: {_state.LastAppliedAt}",
                    Tone = _state.LastCopiedFileCount > 0 ? "success" : "neutral"
                }
            };
        }

        private List<Rd2SolutionStateItemModel> BuildDiagnostics(int packagedFilesCount, string configuredGameDir, bool gameDirExists)
        {
            var items = new List<Rd2SolutionStateItemModel>();

            if (packagedFilesCount == 0)
            {
                items.Add(new Rd2SolutionStateItemModel
                {
                    Component = "Contenido empaquetado",
                    Status = "Faltante",
                    Detail = "El output actual del launcher no contiene la carpeta de RD2 que se debe copiar.",
                    Tone = "warning"
                });
            }

            if (!gameDirExists)
            {
                items.Add(new Rd2SolutionStateItemModel
                {
                    Component = "Ruta del juego",
                    Status = string.IsNullOrWhiteSpace(configuredGameDir) ? "Sin definir" : "No valida",
                    Detail = string.IsNullOrWhiteSpace(configuredGameDir)
                        ? "Usa Detectar carpeta del juego o selecciona una ruta manual."
                        : "La ruta guardada no existe. Corrigela antes de aplicar.",
                    Tone = "warning"
                });
            }

            if (_config.CreateBackup)
            {
                items.Add(new Rd2SolutionStateItemModel
                {
                    Component = "Respaldo",
                    Status = "Antes de copiar",
                    Detail = $"Los archivos reemplazados se guardaran en {LauncherPaths.Rd2SolutionBackupRoot}.",
                    Tone = "accent"
                });
            }

            if (items.Count == 0)
            {
                items.Add(new Rd2SolutionStateItemModel
                {
                    Component = "Diagnostico",
                    Status = "Listo",
                    Detail = "El paquete esta integrado y la carpeta del juego ya se puede usar.",
                    Tone = "success"
                });
            }

            return items;
        }

        private static string GetPackagedSourceDir()
        {
            return Path.Combine(AppContext.BaseDirectory, "BundledSolutions", "Rd2");
        }

        private static int CountFiles(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
            {
                return 0;
            }

            try
            {
                return Directory.EnumerateFiles(directoryPath, "*", SearchOption.AllDirectories).Count();
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return 0;
            }
        }

        private static void PrepareBackupRoot()
        {
            if (Directory.Exists(LauncherPaths.Rd2SolutionBackupRoot))
            {
                // Cada aplicacion genera un respaldo limpio del ultimo estado previo para evitar mezclar versiones.
                Directory.Delete(LauncherPaths.Rd2SolutionBackupRoot, recursive: true);
            }

            Directory.CreateDirectory(LauncherPaths.Rd2SolutionBackupRoot);
        }

        private static Rd2SolutionConfigModel CloneConfig(Rd2SolutionConfigModel config)
        {
            return new Rd2SolutionConfigModel
            {
                GameDir = config.GameDir,
                CreateBackup = config.CreateBackup
            };
        }

        private static List<Rd2SolutionLogEntryModel> CloneLogs(IEnumerable<Rd2SolutionLogEntryModel> logs)
        {
            return logs.Select(entry => new Rd2SolutionLogEntryModel
            {
                Timestamp = entry.Timestamp,
                Level = entry.Level,
                Message = entry.Message
            }).ToList();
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
                // TODO: Empty catch block - needs proper error handling.
                return default;
            }
        }

        private void WriteJson<T>(string path, T value)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(value, _jsonOptions));
        }

        private void WriteLog(string message, string level = "INFO")
        {
            _state.Logs.Add(new Rd2SolutionLogEntryModel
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
            WriteJson(LauncherPaths.Rd2SolutionStateFilePath, _state);
        }

        private void RaiseStateChanged()
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }
    }
}
