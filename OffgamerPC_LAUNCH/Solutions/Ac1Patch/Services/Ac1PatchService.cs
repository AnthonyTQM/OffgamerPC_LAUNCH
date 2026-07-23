using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using OffgamerPC_LAUNCH.Services;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Models;

namespace OffgamerPC_LAUNCH.Solutions.Ac1Patch.Services
{
    /// <summary>
    /// Replica dentro del launcher el fix de Assassin's Creed 1 basado en hosts y parcheo binario del ejecutable.
    /// </summary>
    /// <remarks>
    /// El modulo puede bloquear dominios de Ubisoft en <c>hosts</c> y reemplazar la cadena ASCII
    /// <c>gconnect.ubi.com</c> por una variante anulada dentro de los ejecutables administrados.
    /// </remarks>
    public sealed partial class Ac1PatchService : IAc1PatchService
    {
        private const int MaxLogEntries = 120;
        private const string SteamAppId = "15100";
        private const string HostsStartMarker = "# BEGIN AC1 Ubisoft freeze fix";
        private const string HostsEndMarker = "# END AC1 Ubisoft freeze fix";

        private static readonly string[] ManagedHostsEntries =
        {
            "127.0.0.1 gconnect.ubi.com",
            "127.0.0.1 uts.ubi.com"
        };

        private static readonly string[] ExecutableNames =
        {
            "AssassinsCreed_Dx9.exe",
            "AssassinsCreed_Dx10.exe"
        };

        private static readonly byte[] SearchBytes = Encoding.ASCII.GetBytes("gconnect.ubi.com");
        private static readonly byte[] PatchedBytes = BuildPatchedBytes();

        private readonly object _sync = new();
        private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        private Ac1PatchConfigModel _config;
        private Ac1PatchStateModel _state;
        private bool _disposed;

        /// <summary>
        /// Inicializa el modulo AC1 cargando configuracion y estado persistidos.
        /// </summary>
        public Ac1PatchService()
        {
            LauncherPaths.EnsureDirectories();
            _config = LoadConfig();
            _state = LoadState();
            WriteLog("Modulo de parche AC1 inicializado.");
            PersistState();
        }

        /// <summary>
        /// Se dispara cuando cambia el estado del modulo y la UI debe reconstruir su snapshot.
        /// </summary>
        public event EventHandler? StateChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo AC1.
        /// </summary>
        /// <returns>Snapshot listo para el frontend.</returns>
        public Ac1PatchSnapshotModel GetSnapshot()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                return BuildSnapshot();
            }
        }

        /// <summary>
        /// Aplica los pasos configurados del fix de AC1.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public Ac1PatchCommandResult ApplyFix()
        {
            Ac1PatchCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();
                result = ApplyFixCore();
                PersistState();
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Revierte el bloque de hosts y restaura backups de ejecutables cuando existen.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public Ac1PatchCommandResult UndoFix()
        {
            Ac1PatchCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();
                result = UndoFixCore();
                PersistState();
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Recalcula diagnosticos y persiste el estado resultante.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public Ac1PatchCommandResult RunDiagnostics()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                var snapshot = BuildSnapshot();
                WriteLog("Diagnostico del parche AC1 actualizado.");
                if (snapshot.ResolvedGameDir != "No detectado")
                {
                    _state.LastResolvedGameDir = snapshot.ResolvedGameDir;
                }

                PersistState();
            }

            RaiseStateChanged();
            return new Ac1PatchCommandResult("info", "Diagnostico actualizado.");
        }

        /// <summary>
        /// Guarda la configuracion editable del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public Ac1PatchCommandResult SaveConfiguration(Ac1PatchConfigModel config)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                var normalizedPath = NormalizePathCandidate(config?.GameDir);
                if (!string.IsNullOrWhiteSpace(normalizedPath) && !Directory.Exists(normalizedPath))
                {
                    return new Ac1PatchCommandResult("error", "La ruta manual no existe.");
                }

                _config = new Ac1PatchConfigModel
                {
                    GameDir = normalizedPath ?? string.Empty,
                    ApplyHostsFix = config?.ApplyHostsFix ?? true,
                    PatchExecutables = config?.PatchExecutables ?? true
                };

                WriteJson(LauncherPaths.Ac1PatchConfigFilePath, _config);
                WriteLog("Configuracion del parche AC1 guardada.");
                PersistState();
            }

            RaiseStateChanged();
            return new Ac1PatchCommandResult("success", "Configuracion guardada.");
        }

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public Ac1PatchCommandResult ResetConfiguration()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                _config = new Ac1PatchConfigModel();
                WriteJson(LauncherPaths.Ac1PatchConfigFilePath, _config);
                WriteLog("Configuracion del parche AC1 restaurada.");
                PersistState();
            }

            RaiseStateChanged();
            return new Ac1PatchCommandResult("success", "Configuracion restaurada.");
        }

        /// <summary>
        /// Marca el modulo como descartado y libera el acceso futuro.
        /// </summary>
        public void Dispose()
        {
            lock (_sync)
            {
                _disposed = true;
            }
        }

        private Ac1PatchConfigModel LoadConfig()
        {
            var config = ReadJson<Ac1PatchConfigModel>(LauncherPaths.Ac1PatchConfigFilePath) ?? new Ac1PatchConfigModel();
            config.GameDir = NormalizePathCandidate(config.GameDir) ?? string.Empty;

            if (!File.Exists(LauncherPaths.Ac1PatchConfigFilePath))
            {
                WriteJson(LauncherPaths.Ac1PatchConfigFilePath, config);
            }

            return config;
        }

        private Ac1PatchStateModel LoadState()
        {
            var state = ReadJson<Ac1PatchStateModel>(LauncherPaths.Ac1PatchStateFilePath) ?? new Ac1PatchStateModel();
            state.Logs ??= new List<Ac1PatchLogEntryModel>();
            state.LastResolvedGameDir = NormalizePathCandidate(state.LastResolvedGameDir) ?? string.Empty;

            if (!File.Exists(LauncherPaths.Ac1PatchStateFilePath))
            {
                WriteJson(LauncherPaths.Ac1PatchStateFilePath, state);
            }

            return state;
        }

        private Ac1PatchSnapshotModel BuildSnapshot()
        {
            var isAdmin = IsCurrentProcessElevated();
            var resolvedGameDir = ResolveGameDirectory(_config.GameDir);
            var hostsStatus = GetHostsStatus();
            var executableStatuses = GetExecutableStatuses(resolvedGameDir);

            return new Ac1PatchSnapshotModel
            {
                Config = CloneConfig(_config),
                Banner = BuildBanner(hostsStatus, executableStatuses, resolvedGameDir),
                LastAppliedAt = string.IsNullOrWhiteSpace(_state.LastAppliedAt) ? "Nunca" : _state.LastAppliedAt,
                ResolvedGameDir = string.IsNullOrWhiteSpace(resolvedGameDir) ? "No detectado" : resolvedGameDir,
                HostsStatus = hostsStatus.Present ? "Aplicado" : "Pendiente",
                ExecutableStatus = SummarizeExecutableStatus(executableStatuses),
                CanApply = true,
                CanUndo = hostsStatus.Present || executableStatuses.Any(status => status.BackupExists),
                StateRows = BuildStateRows(isAdmin, resolvedGameDir, hostsStatus, executableStatuses),
                Diagnostics = BuildDiagnostics(isAdmin, resolvedGameDir, hostsStatus, executableStatuses),
                Logs = CloneLogs(_state.Logs)
            };
        }

        private Ac1PatchCommandResult ApplyFixCore()
        {
            WriteLog("Aplicando solucion para congelamientos de Assassin's Creed 1...");

            var warnings = new List<string>();
            var appliedSomething = false;

            if (_config.ApplyHostsFix)
            {
                if (IsCurrentProcessElevated())
                {
                    SetHostsFixAsync().GetAwaiter().GetResult();
                    appliedSomething = true;
                }
                else
                {
                    const string warning = "Hosts omitido para evitar UAC. Ejecuta el launcher como administrador si tambien quieres ese paso.";
                    WriteLog(warning, "WARN");
                    warnings.Add(warning);
                }
            }
            else
            {
                WriteLog("Hosts omitido por configuracion.");
            }

            if (_config.PatchExecutables)
            {
                var resolvedGameDir = ResolveGameDirectory(_config.GameDir);
                if (string.IsNullOrWhiteSpace(resolvedGameDir))
                {
                    const string warning = "No se encontro el directorio del juego. Usa la ruta manual si quieres forzar el parche del exe.";
                    WriteLog(warning, "WARN");
                    warnings.Add(warning);
                }
                else
                {
                    // El flujo de ejecutables solo continua cuando se pudo resolver una carpeta concreta,
                    // porque el parche necesita operar sobre bytes exactos y dejar backups junto al exe original.
                    _state.LastResolvedGameDir = resolvedGameDir;
                    var summary = PatchExecutables(resolvedGameDir);
                    appliedSomething |= summary.ModifiedCount > 0 || summary.AlreadyPatchedCount > 0;
                    if (summary.ModifiedCount == 0 && summary.AlreadyPatchedCount == 0)
                    {
                        warnings.Add("No se aplicaron cambios en los ejecutables.");
                    }
                }
            }
            else
            {
                WriteLog("Parche de ejecutables omitido por configuracion.");
            }

            _state.LastAppliedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            _state.LastAction = "apply";
            return BuildResult(appliedSomething, warnings, "No se aplicaron cambios. Revisa permisos y ruta del juego.");
        }

        private Ac1PatchCommandResult UndoFixCore()
        {
            WriteLog("Revirtiendo solucion de Assassin's Creed 1...");

            var warnings = new List<string>();
            var revertedSomething = false;

            if (_config.ApplyHostsFix)
            {
                if (IsCurrentProcessElevated())
                {
                    RemoveHostsFixAsync().GetAwaiter().GetResult();
                    revertedSomething = true;
                }
                else
                {
                    const string warning = "No se pudo revertir hosts sin permisos de administrador.";
                    WriteLog(warning, "WARN");
                    warnings.Add(warning);
                }
            }
            else
            {
                WriteLog("Reversion de hosts omitida por configuracion.");
            }

            if (_config.PatchExecutables)
            {
                var resolvedGameDir = ResolveGameDirectory(_config.GameDir);
                if (string.IsNullOrWhiteSpace(resolvedGameDir))
                {
                    const string warning = "No se encontro el directorio del juego para restaurar los backups.";
                    WriteLog(warning, "WARN");
                    warnings.Add(warning);
                }
                else
                {
                    _state.LastResolvedGameDir = resolvedGameDir;
                    var summary = RestoreExecutables(resolvedGameDir);
                    revertedSomething |= summary.RestoredCount > 0;
                    if (summary.RestoredCount == 0)
                    {
                        warnings.Add("No se encontraron backups para restaurar.");
                    }
                }
            }
            else
            {
                WriteLog("Reversion de ejecutables omitida por configuracion.");
            }

            _state.LastAction = "undo";
            return BuildResult(revertedSomething, warnings, "No se revirtieron cambios. Revisa permisos y backups.");
        }

        private Ac1PatchCommandResult BuildResult(bool changed, IReadOnlyCollection<string> warnings, string emptyMessage)
        {
            if (changed && warnings.Count == 0)
            {
                WriteLog("Proceso completado.");
                return new Ac1PatchCommandResult("success", "Proceso completado.");
            }

            if (changed)
            {
                WriteLog("Proceso completado con advertencias.", "WARN");
                return new Ac1PatchCommandResult("warning", "Proceso completado con advertencias. Revisa el panel.");
            }

            WriteLog("No se aplicaron cambios.", "WARN");
            return new Ac1PatchCommandResult("warning", emptyMessage);
        }

        private Ac1PatchStatusCardModel BuildBanner(
            HostsStatusResult hostsStatus,
            IReadOnlyList<ExecutableStatusResult> executableStatuses,
            string? resolvedGameDir)
        {
            var anyPatched = executableStatuses.Any(status => status.State == ExecutableState.Patched);
            var anyUnknown = executableStatuses.Any(status => status.State == ExecutableState.Unknown);
            var allPatched = executableStatuses.Count > 0 &&
                executableStatuses.All(status => status.State is ExecutableState.Patched or ExecutableState.Missing);

            if (hostsStatus.Present || anyPatched)
            {
                return new Ac1PatchStatusCardModel
                {
                    Title = "Solucion parcial o total aplicada",
                    Detail = allPatched
                        ? "Las entradas de hosts o los ejecutables ya reflejan el fix integrado."
                        : "Hay cambios activos. Revisa el estado del hosts y de cada ejecutable.",
                    Tone = allPatched ? "success" : "warning"
                };
            }

            if (anyUnknown)
            {
                return new Ac1PatchStatusCardModel
                {
                    Title = "Firma de ejecutable no reconocida",
                    Detail = "El launcher encontro un ejecutable con bytes distintos al patron esperado. No se modificara automaticamente.",
                    Tone = "warning"
                };
            }

            if (_config.PatchExecutables && string.IsNullOrWhiteSpace(resolvedGameDir))
            {
                return new Ac1PatchStatusCardModel
                {
                    Title = "Falta detectar Assassin's Creed 1",
                    Detail = "El bypass de hosts esta listo, pero para el parche del exe necesitas una ruta valida o una deteccion automatica correcta.",
                    Tone = "warning"
                };
            }

            return new Ac1PatchStatusCardModel
            {
                Title = "Listo para aplicar la solucion",
                Detail = "Este modulo replica el script de AC1 dentro del launcher y mantiene el mismo flujo de hosts + parche opcional del ejecutable.",
                Tone = "accent"
            };
        }

        private List<Ac1PatchStateItemModel> BuildStateRows(
            bool isAdmin,
            string? resolvedGameDir,
            HostsStatusResult hostsStatus,
            IReadOnlyList<ExecutableStatusResult> executableStatuses)
        {
            var items = new List<Ac1PatchStateItemModel>
            {
                new()
                {
                    Component = "Permisos",
                    Status = isAdmin ? "Administrador" : "Usuario estandar",
                    Detail = isAdmin
                        ? "El launcher puede escribir en hosts si asi lo pides."
                        : "Sin privilegios elevados, el paso de hosts se omitira para evitar UAC.",
                    Tone = isAdmin ? "success" : "warning"
                },
                new()
                {
                    Component = "Archivo hosts",
                    Status = hostsStatus.Present ? "Aplicado" : "Pendiente",
                    Detail = hostsStatus.Message,
                    Tone = hostsStatus.Present ? "success" : "warning"
                },
                new()
                {
                    Component = "Juego AC1",
                    Status = string.IsNullOrWhiteSpace(resolvedGameDir) ? "No detectado" : "Detectado",
                    Detail = string.IsNullOrWhiteSpace(resolvedGameDir)
                        ? "No se encontro el directorio del juego."
                        : resolvedGameDir,
                    Tone = string.IsNullOrWhiteSpace(resolvedGameDir) ? "warning" : "success"
                }
            };

            items.AddRange(executableStatuses.Select(status => new Ac1PatchStateItemModel
            {
                Component = status.Name,
                Status = status.State switch
                {
                    ExecutableState.Patched => "Patcheado",
                    ExecutableState.Unpatched => "Original",
                    ExecutableState.Unknown => "Firma desconocida",
                    _ => "No encontrado"
                },
                Detail = status.Message,
                Tone = status.State switch
                {
                    ExecutableState.Patched => "success",
                    ExecutableState.Unpatched => "warning",
                    ExecutableState.Unknown => "warning",
                    _ => "neutral"
                }
            }));

            return items;
        }

        private List<Ac1PatchStateItemModel> BuildDiagnostics(
            bool isAdmin,
            string? resolvedGameDir,
            HostsStatusResult hostsStatus,
            IReadOnlyList<ExecutableStatusResult> executableStatuses)
        {
            var items = new List<Ac1PatchStateItemModel>();

            if (_config.ApplyHostsFix)
            {
                items.Add(new Ac1PatchStateItemModel
                {
                    Component = "Hosts",
                    Status = hostsStatus.Present ? "Listo" : isAdmin ? "Pendiente" : "Requiere admin",
                    Detail = isAdmin
                        ? "Puedes aplicar o quitar el bloqueo local de Ubisoft desde el launcher."
                        : "Para editar hosts debes abrir el launcher como administrador.",
                    Tone = hostsStatus.Present ? "success" : isAdmin ? "accent" : "warning"
                });
            }

            if (_config.PatchExecutables)
            {
                items.Add(new Ac1PatchStateItemModel
                {
                    Component = "Ruta del juego",
                    Status = string.IsNullOrWhiteSpace(resolvedGameDir) ? "No detectada" : "Resuelta",
                    Detail = string.IsNullOrWhiteSpace(resolvedGameDir)
                        ? "Indica una ruta manual si tu instalacion no aparece en Steam, Ubisoft o rutas comunes."
                        : resolvedGameDir,
                    Tone = string.IsNullOrWhiteSpace(resolvedGameDir) ? "warning" : "success"
                });

                if (executableStatuses.All(status => status.State == ExecutableState.Missing))
                {
                    items.Add(new Ac1PatchStateItemModel
                    {
                        Component = "Ejecutables",
                        Status = "Sin archivos",
                        Detail = "No se encontraron AssassinsCreed_Dx9.exe o AssassinsCreed_Dx10.exe en la ruta detectada.",
                        Tone = "warning"
                    });
                }
            }

            if (items.Count == 0)
            {
                items.Add(new Ac1PatchStateItemModel
                {
                    Component = "Diagnostico",
                    Status = "Sin tareas activas",
                    Detail = "La configuracion actual no tiene pasos habilitados.",
                    Tone = "neutral"
                });
            }

            return items;
        }

        private PatchOperationSummary PatchExecutables(string resolvedGameDir)
        {
            var summary = new PatchOperationSummary();

            foreach (var exeName in ExecutableNames)
            {
                var exePath = Path.Combine(resolvedGameDir, exeName);
                var status = GetExecutableStatus(exePath, exeName);

                switch (status.State)
                {
                    case ExecutableState.Missing:
                        summary.MissingCount++;
                        WriteLog($"{exeName}: no existe en la ruta detectada.", "WARN");
                        break;

                    case ExecutableState.Patched:
                        summary.AlreadyPatchedCount++;
                        WriteLog($"{exeName}: ya estaba parcheado.");
                        break;

                    case ExecutableState.Unknown:
                        summary.UnknownCount++;
                        WriteLog($"{exeName}: firma desconocida, no se modifico.", "WARN");
                        break;

                    case ExecutableState.Unpatched:
                        if (!TestFileWritable(exePath))
                        {
                            summary.WriteDeniedCount++;
                            WriteLog($"{exeName}: no hay permiso de escritura para aplicar el parche.", "WARN");
                            break;
                        }

                        var backupPath = exePath + ".bak";
                        if (!File.Exists(backupPath))
                        {
                            File.Copy(exePath, backupPath);
                        }

                        var buffer = File.ReadAllBytes(exePath);
                        // El parche no recompila ni reescribe estructuras PE: solo invalida la firma ASCII
                        // de gconnect.ubi.com poniendo a cero el primer byte de cada ocurrencia encontrada.
                        foreach (var offset in FindPatternOffsets(buffer, SearchBytes))
                        {
                            buffer[offset] = 0;
                        }

                        File.WriteAllBytes(exePath, buffer);
                        summary.ModifiedCount++;
                        WriteLog($"{exeName}: parcheado. Backup: {backupPath}");
                        break;
                }
            }

            return summary;
        }

        private PatchOperationSummary RestoreExecutables(string resolvedGameDir)
        {
            var summary = new PatchOperationSummary();

            foreach (var exeName in ExecutableNames)
            {
                var exePath = Path.Combine(resolvedGameDir, exeName);
                var backupPath = exePath + ".bak";

                if (!File.Exists(backupPath))
                {
                    summary.BackupMissingCount++;
                    WriteLog($"{exeName}: no hay backup para restaurar.", "WARN");
                    continue;
                }

                if (!TestFileWritable(exePath))
                {
                    summary.WriteDeniedCount++;
                    WriteLog($"{exeName}: no hay permiso de escritura para restaurar.", "WARN");
                    continue;
                }

                File.Copy(backupPath, exePath, overwrite: true);
                summary.RestoredCount++;
                WriteLog($"{exeName}: restaurado desde backup.");
            }

            return summary;
        }

        private string? ResolveGameDirectory(string? requestedPath)
        {
            var preferred = new List<string>();
            AddUniquePath(preferred, requestedPath);
            AddUniquePath(preferred, _state.LastResolvedGameDir);

            foreach (var candidate in preferred)
            {
                var resolved = ResolveCandidatePath(candidate);
                if (!string.IsNullOrWhiteSpace(resolved))
                {
                    return resolved;
                }
            }

            // Si la ruta manual o la ultima detectada ya no sirven, se exploran varias fuentes del sistema
            // para localizar una instalacion valida sin depender de un unico launcher o layout de carpetas.
            var roots = new List<string>();
            foreach (var source in new[]
            {
                GetSteamCandidates(),
                GetUbisoftRegistryCandidates(),
                GetUbisoftSettingsCandidates(),
                GetUninstallCandidates(),
                GetCommonCandidates()
            })
            {
                foreach (var candidate in source)
                {
                    AddUniquePath(roots, candidate);
                }
            }

            foreach (var candidate in roots)
            {
                var resolved = ResolveCandidatePath(candidate);
                if (!string.IsNullOrWhiteSpace(resolved))
                {
                    return resolved;
                }
            }

            return null;
        }

        private string? ResolveCandidatePath(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !Directory.Exists(candidate))
            {
                return null;
            }

            if (ContainsGameExecutables(candidate))
            {
                return candidate;
            }

            return FindGameDirectoriesUnderRoot(candidate).FirstOrDefault();
        }

        private IEnumerable<string> GetSteamCandidates()
        {
            var roots = new List<string>();
            foreach (var candidate in new[] { @"C:\Program Files (x86)\Steam", @"C:\Program Files\Steam" })
            {
                AddUniquePath(roots, candidate);
            }

            foreach (var registryPath in new[]
            {
                @"HKCU:\Software\Valve\Steam",
                @"HKLM:\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKLM:\SOFTWARE\Valve\Steam"
            })
            {
                using var key = OpenRegistryKey(registryPath);
                if (key == null)
                {
                    continue;
                }

                AddUniquePath(roots, key.GetValue("SteamPath") as string);
                AddUniquePath(roots, key.GetValue("InstallPath") as string);
            }

            var candidates = new List<string>();
            foreach (var steamRoot in roots)
            {
                var steamAppsPath = Path.Combine(steamRoot, "steamapps");
                var libraryFile = Path.Combine(steamAppsPath, "libraryfolders.vdf");
                AddUniquePath(candidates, Path.Combine(steamAppsPath, "common"));

                if (!File.Exists(libraryFile))
                {
                    continue;
                }

                string libraryContent;
                try
                {
                    libraryContent = File.ReadAllText(libraryFile);
                }
                catch (Exception ex)
                {
                    WriteLog($"Error: {ex.Message}", "WARN");
                    continue;
                }

                foreach (Match match in Regex.Matches(libraryContent, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                {
                    var libraryRoot = match.Groups[1].Value.Replace("\\\\", "\\");
                    var steamAppsRoot = Path.Combine(libraryRoot, "steamapps");
                    var manifestPath = Path.Combine(steamAppsRoot, $"appmanifest_{SteamAppId}.acf");
                    AddUniquePath(candidates, Path.Combine(steamAppsRoot, "common"));

                    if (!File.Exists(manifestPath))
                    {
                        continue;
                    }

                    string manifestContent;
                    try
                    {
                        manifestContent = File.ReadAllText(manifestPath);
                    }
                    catch (Exception ex)
                    {
                        WriteLog($"Error: {ex.Message}", "WARN");
                        continue;
                    }

                    var installDirMatch = Regex.Match(manifestContent, "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    if (installDirMatch.Success)
                    {
                        AddUniquePath(candidates, Path.Combine(Path.Combine(steamAppsRoot, "common"), installDirMatch.Groups[1].Value));
                    }
                }
            }

            return candidates;
        }

        private IEnumerable<string> GetUbisoftRegistryCandidates()
        {
            var candidates = new List<string>();

            foreach (var registryPath in new[]
            {
                @"HKLM:\SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs",
                @"HKLM:\SOFTWARE\Ubisoft\Launcher\Installs",
                @"HKCU:\SOFTWARE\Ubisoft\Launcher\Installs"
            })
            {
                using var key = OpenRegistryKey(registryPath);
                if (key == null)
                {
                    continue;
                }

                foreach (var value in GetRegistryStringValues(key))
                {
                    AddUniquePath(candidates, value);
                }

                foreach (var subKeyName in key.GetSubKeyNames())
                {
                    using var subKey = key.OpenSubKey(subKeyName);
                    if (subKey == null)
                    {
                        continue;
                    }

                    foreach (var value in GetRegistryStringValues(subKey))
                    {
                        AddUniquePath(candidates, value);
                    }
                }
            }

            return candidates;
        }

        private IEnumerable<string> GetUbisoftSettingsCandidates()
        {
            var candidates = new List<string>();
            var settingsPaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Ubisoft", "Ubisoft Game Launcher", "settings.yaml"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ubisoft", "Ubisoft Game Launcher", "settings.yaml"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ubisoft Game Launcher", "settings.yaml"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Ubisoft", "Ubisoft Game Launcher", "settings.yaml")
            };

            foreach (var settingsPath in settingsPaths)
            {
                if (!File.Exists(settingsPath))
                {
                    continue;
                }

                string content;
                try
                {
                    content = File.ReadAllText(settingsPath);
                }
                catch (Exception ex)
                {
                    WriteLog($"Error: {ex.Message}", "WARN");
                    continue;
                }

                foreach (Match match in Regex.Matches(content, "[A-Za-z]:\\\\\\\\[^\"\\r\\n]+"))
                {
                    AddUniquePath(candidates, match.Value.Replace("\\\\", "\\"));
                }
            }

            return candidates;
        }

        private IEnumerable<string> GetUninstallCandidates()
        {
            var candidates = new List<string>();

            foreach (var registryPath in new[]
            {
                @"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
                @"HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"
            })
            {
                using var root = OpenRegistryKey(registryPath);
                if (root == null)
                {
                    continue;
                }

                foreach (var subKeyName in root.GetSubKeyNames())
                {
                    using var subKey = root.OpenSubKey(subKeyName);
                    if (subKey == null)
                    {
                        continue;
                    }

                    var displayName = subKey.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(displayName) || !Regex.IsMatch(displayName, "Assassin.?s Creed", RegexOptions.IgnoreCase))
                    {
                        continue;
                    }

                    AddUniquePath(candidates, subKey.GetValue("InstallLocation") as string);
                    AddUniquePath(candidates, subKey.GetValue("DisplayIcon") as string);
                }
            }

            return candidates;
        }

        private IEnumerable<string> GetCommonCandidates()
        {
            var candidates = new List<string>();

            foreach (var candidate in new[]
            {
                @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed",
                @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Director's Cut Edition",
                @"C:\Program Files (x86)\Steam\steamapps\common\Assassin's Creed Director's Cut Edition",
                @"C:\Program Files (x86)\Steam\steamapps\common\Assassin's Creed Director's Cut",
                @"C:\Program Files (x86)\Steam\steamapps\common\Assassin's Creed",
                @"C:\Program Files\Steam\steamapps\common\Assassin's Creed Director's Cut Edition",
                @"C:\Program Files\Steam\steamapps\common\Assassin's Creed Director's Cut",
                @"C:\Program Files\Steam\steamapps\common\Assassin's Creed",
                @"C:\GOG Games\Assassin's Creed Director's Cut",
                @"C:\GOG Games\Assassin's Creed",
                @"C:\Program Files (x86)\GOG Galaxy\Games\Assassin's Creed Director's Cut"
            })
            {
                AddUniquePath(candidates, candidate);
            }

            foreach (var drive in DriveInfo.GetDrives().Where(drive => drive.IsReady))
            {
                AddUniquePath(candidates, Path.Combine(drive.RootDirectory.FullName, "SteamLibrary", "steamapps", "common"));
                AddUniquePath(candidates, Path.Combine(drive.RootDirectory.FullName, "Ubisoft"));
                AddUniquePath(candidates, Path.Combine(drive.RootDirectory.FullName, "Games"));
                AddUniquePath(candidates, Path.Combine(drive.RootDirectory.FullName, "Juegos"));
                AddUniquePath(candidates, Path.Combine(drive.RootDirectory.FullName, "GOG Games"));
            }

            return candidates;
        }

        private IEnumerable<string> FindGameDirectoriesUnderRoot(string root)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                return results;
            }

            try
            {
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    MatchCasing = MatchCasing.CaseInsensitive
                };

                foreach (var match in Directory.EnumerateFiles(root, "AssassinsCreed_*.exe", options))
                {
                    AddUniquePath(results, Path.GetDirectoryName(match));
                }
            }
            catch (Exception ex)
            {
                WriteLog($"Error: {ex.Message}", "WARN");
            }

            return results;
        }

        private bool ContainsGameExecutables(string directoryPath)
        {
            return ExecutableNames.Any(exeName => File.Exists(Path.Combine(directoryPath, exeName)));
        }

        private HostsStatusResult GetHostsStatus()
        {
            var hostsPath = GetHostsPath();
            if (!File.Exists(hostsPath))
            {
                return new HostsStatusResult(false, "No se encontro el archivo hosts.");
            }

            string content;
            try
            {
                content = File.ReadAllText(hostsPath);
            }
            catch (Exception ex)
            {
                return new HostsStatusResult(false, $"No se pudo leer hosts: {ex.Message}");
            }

            var missingEntries = ManagedHostsEntries.Where(entry =>
                !Regex.IsMatch(content, $"(?m)^\\s*{Regex.Escape(entry)}\\s*$")).ToList();

            return missingEntries.Count == 0
                ? new HostsStatusResult(true, "Las entradas administradas estan presentes.")
                : new HostsStatusResult(false, "Faltan una o mas entradas administradas.");
        }

        private IReadOnlyList<ExecutableStatusResult> GetExecutableStatuses(string? resolvedGameDir)
        {
            if (string.IsNullOrWhiteSpace(resolvedGameDir))
            {
                return ExecutableNames.Select(name => new ExecutableStatusResult(
                    name,
                    Path.Combine("No detectado", name),
                    ExecutableState.Missing,
                    "No se pudo resolver el directorio del juego.",
                    false)).ToList();
            }

            return ExecutableNames.Select(name => GetExecutableStatus(Path.Combine(resolvedGameDir, name), name)).ToList();
        }

        private ExecutableStatusResult GetExecutableStatus(string path, string name)
        {
            if (!File.Exists(path))
            {
                return new ExecutableStatusResult(name, path, ExecutableState.Missing, "No existe.", File.Exists(path + ".bak"));
            }

            byte[] buffer;
            try
            {
                buffer = File.ReadAllBytes(path);
            }
            catch (Exception ex)
            {
                return new ExecutableStatusResult(name, path, ExecutableState.Unknown, $"No se pudo leer: {ex.Message}", File.Exists(path + ".bak"));
            }

            var unpatchedOffsets = FindPatternOffsets(buffer, SearchBytes);
            var patchedOffsets = FindPatternOffsets(buffer, PatchedBytes);

            if (unpatchedOffsets.Count > 0)
            {
                return new ExecutableStatusResult(name, path, ExecutableState.Unpatched, "Se encontro la cadena original.", File.Exists(path + ".bak"));
            }

            if (patchedOffsets.Count > 0)
            {
                return new ExecutableStatusResult(name, path, ExecutableState.Patched, "El ejecutable ya esta parcheado.", File.Exists(path + ".bak"));
            }

            return new ExecutableStatusResult(name, path, ExecutableState.Unknown, "No se encontro una firma conocida.", File.Exists(path + ".bak"));
        }

        private async Task SetHostsFixAsync()
        {
            var hostsPath = GetHostsPath();

            if (File.Exists(hostsPath))
            {
                try
                {
                    var backupPath = hostsPath + ".bak";
                    if (!File.Exists(backupPath))
                    {
                        File.Copy(hostsPath, backupPath);
                        WriteLog($"Backup de hosts creado en: {backupPath}");
                    }
                }
                catch (Exception ex)
                {
                    WriteLog($"Error al crear backup de hosts: {ex.Message}", "WARN");
                }
            }

            var content = File.Exists(hostsPath) ? await File.ReadAllTextAsync(hostsPath) : string.Empty;
            var cleanContent = RemoveManagedHostsBlock(content);

            if (cleanContent.Length > 0 &&
                !cleanContent.EndsWith("\r\n", StringComparison.Ordinal) &&
                !cleanContent.EndsWith("\n", StringComparison.Ordinal))
            {
                cleanContent += "\r\n";
            }

            // Se administra un bloque delimitado por marcadores para poder agregar y quitar solo estas entradas
            // sin tocar lineas ajenas del archivo hosts del sistema.
            await File.WriteAllTextAsync(hostsPath, cleanContent + GetManagedHostsBlock() + "\r\n", new UTF8Encoding(false));
            FlushDns();
            WriteLog("Hosts actualizado y cache DNS limpiada.");
        }

        private async Task RemoveHostsFixAsync()
        {
            var hostsPath = GetHostsPath();
            if (!File.Exists(hostsPath))
            {
                WriteLog("No existe el archivo hosts en esta maquina.", "WARN");
                return;
            }

            var content = await File.ReadAllTextAsync(hostsPath);
            await File.WriteAllTextAsync(hostsPath, RemoveManagedHostsBlock(content), new UTF8Encoding(false));
            FlushDns();
            WriteLog("Bloque administrado eliminado del hosts.");
        }

        private static string GetManagedHostsBlock()
        {
            return string.Join("\r\n", new[] { HostsStartMarker }.Concat(ManagedHostsEntries).Concat(new[] { HostsEndMarker }));
        }

        private static string RemoveManagedHostsBlock(string content)
        {
            var pattern = "(?ms)^" + Regex.Escape(HostsStartMarker) + "\\r?\\n.*?^" + Regex.Escape(HostsEndMarker) + "\\r?\\n?";
            return Regex.Replace(content ?? string.Empty, pattern, string.Empty);
        }

        private static List<int> FindPatternOffsets(byte[] buffer, byte[] pattern)
        {
            var offsets = new List<int>();
            if (buffer.Length < pattern.Length || pattern.Length == 0)
            {
                return offsets;
            }

            for (var index = 0; index <= buffer.Length - pattern.Length; index++)
            {
                var matched = true;
                for (var patternIndex = 0; patternIndex < pattern.Length; patternIndex++)
                {
                    if (buffer[index + patternIndex] != pattern[patternIndex])
                    {
                        matched = false;
                        break;
                    }
                }

                if (matched)
                {
                    offsets.Add(index);
                }
            }

            return offsets;
        }

        private static byte[] BuildPatchedBytes()
        {
            var buffer = (byte[])SearchBytes.Clone();
            // El primer byte nulo rompe la cadena esperada por el binario sin cambiar su longitud.
            buffer[0] = 0;
            return buffer;
        }

        private static string SummarizeExecutableStatus(IReadOnlyList<ExecutableStatusResult> statuses)
        {
            if (statuses.All(status => status.State == ExecutableState.Missing))
            {
                return "No encontrado";
            }

            if (statuses.Any(status => status.State == ExecutableState.Unknown))
            {
                return "Firma desconocida";
            }

            if (statuses.Any(status => status.State == ExecutableState.Unpatched))
            {
                return "Pendiente";
            }

            if (statuses.Any(status => status.State == ExecutableState.Patched))
            {
                return "Patcheado";
            }

            return "Sin comprobar";
        }

        private bool TestFileWritable(string path)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                return true;
            }
            catch (Exception ex)
            {
                WriteLog($"Error: {ex.Message}", "WARN");
                return false;
            }
        }

        private bool IsCurrentProcessElevated()
        {
            try
            {
                var principal = new WindowsPrincipal(WindowsIdentity.GetCurrent());
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex)
            {
                WriteLog($"Error: {ex.Message}", "WARN");
                return false;
            }
        }

        private static string GetHostsPath()
        {
            return Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");
        }

        private void FlushDns()
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = "ipconfig",
                    Arguments = "/flushdns",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                process?.WaitForExit(5000);
            }
            catch (Exception ex)
            {
                WriteLog($"Error: {ex.Message}", "WARN");
            }
        }

        private static RegistryKey? OpenRegistryKey(string registryPath)
        {
            const string hkcuPrefix = "HKCU:\\";
            const string hklmPrefix = "HKLM:\\";

            if (registryPath.StartsWith(hkcuPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return Registry.CurrentUser.OpenSubKey(registryPath.Substring(hkcuPrefix.Length));
            }

            if (registryPath.StartsWith(hklmPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return Registry.LocalMachine.OpenSubKey(registryPath.Substring(hklmPrefix.Length));
            }

            return null;
        }

        private IEnumerable<string> GetRegistryStringValues(RegistryKey key)
        {
            foreach (var valueName in key.GetValueNames())
            {
                RegistryValueKind valueKind;
                try
                {
                    valueKind = key.GetValueKind(valueName);
                }
                catch (Exception ex)
                {
                    WriteLog($"Error: {ex.Message}", "WARN");
                    continue;
                }

                if (valueKind is not (RegistryValueKind.String or RegistryValueKind.ExpandString))
                {
                    continue;
                }

                if (key.GetValue(valueName) is string value)
                {
                    yield return value;
                }
            }
        }

        private static string? NormalizePathCandidate(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return null;
            }

            var normalized = Environment.ExpandEnvironmentVariables(candidate.Trim().Trim('"')).Replace('/', '\\');
            var exeMatch = Regex.Match(normalized, "^(?<exe>[A-Za-z]:\\\\.+?\\.exe)(,\\d+)?$", RegexOptions.IgnoreCase);
            if (exeMatch.Success)
            {
                normalized = Path.GetDirectoryName(exeMatch.Groups["exe"].Value) ?? normalized;
            }

            if (normalized.Length > 3)
            {
                normalized = normalized.TrimEnd('\\');
            }

            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }

        private static void AddUniquePath(ICollection<string> collection, string? candidate)
        {
            var normalized = NormalizePathCandidate(candidate);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            if (!collection.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                collection.Add(normalized);
            }
        }

        private static Ac1PatchConfigModel CloneConfig(Ac1PatchConfigModel config)
        {
            return new Ac1PatchConfigModel
            {
                GameDir = config.GameDir,
                ApplyHostsFix = config.ApplyHostsFix,
                PatchExecutables = config.PatchExecutables
            };
        }

        private static List<Ac1PatchLogEntryModel> CloneLogs(IEnumerable<Ac1PatchLogEntryModel> logs)
        {
            return logs.Select(entry => new Ac1PatchLogEntryModel
            {
                Timestamp = entry.Timestamp,
                Level = entry.Level,
                Message = entry.Message
            }).ToList();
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
            catch (Exception ex)
            {
                WriteLog($"Error: {ex.Message}", "WARN");
                return default;
            }
        }

        private void WriteJson<T>(string path, T value)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(value, _jsonOptions));
        }

        private void WriteLog(string message, string level = "INFO")
        {
            _state.Logs.Add(new Ac1PatchLogEntryModel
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
            WriteJson(LauncherPaths.Ac1PatchStateFilePath, _state);
        }

        private void RaiseStateChanged()
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        /// <summary>
        /// Resume si el bloqueo esperado en el archivo hosts esta presente y como debe comunicarse.
        /// </summary>
        private sealed class HostsStatusResult
        {
            /// <summary>
            /// Inicializa el resultado de inspeccion del archivo hosts.
            /// </summary>
            /// <param name="present">Indica si el bloqueo esperado esta actualmente aplicado.</param>
            /// <param name="message">Mensaje descriptivo para logs o diagnosticos.</param>
            public HostsStatusResult(bool present, string message)
            {
                Present = present;
                Message = message;
            }

            /// <summary>
            /// Indica si la regla esperada fue encontrada.
            /// </summary>
            public bool Present { get; }

            /// <summary>
            /// Obtiene el mensaje asociado al estado detectado.
            /// </summary>
            public string Message { get; }
        }

        /// <summary>
        /// Describe el estado de parcheo de un ejecutable inspeccionado por la solucion de AC1.
        /// </summary>
        private sealed class ExecutableStatusResult
        {
            /// <summary>
            /// Inicializa un resultado de inspeccion de ejecutable.
            /// </summary>
            /// <param name="name">Nombre amigable del binario evaluado.</param>
            /// <param name="path">Ruta completa del ejecutable inspeccionado.</param>
            /// <param name="state">Estado de parcheo detectado.</param>
            /// <param name="message">Mensaje explicativo del estado observado.</param>
            /// <param name="backupExists">Indica si existe una copia de seguridad para ese binario.</param>
            public ExecutableStatusResult(string name, string path, ExecutableState state, string message, bool backupExists)
            {
                Name = name;
                Path = path;
                State = state;
                Message = message;
                BackupExists = backupExists;
            }

            /// <summary>
            /// Obtiene el nombre amigable del ejecutable.
            /// </summary>
            public string Name { get; }

            /// <summary>
            /// Obtiene la ruta completa del ejecutable.
            /// </summary>
            public string Path { get; }

            /// <summary>
            /// Obtiene el estado de parcheo identificado.
            /// </summary>
            public ExecutableState State { get; }

            /// <summary>
            /// Obtiene el mensaje explicativo asociado al binario.
            /// </summary>
            public string Message { get; }

            /// <summary>
            /// Indica si existe un respaldo disponible para restaurar el binario.
            /// </summary>
            public bool BackupExists { get; }
        }

        /// <summary>
        /// Acumula contadores de una corrida de parcheo o restauracion de ejecutables.
        /// </summary>
        private sealed class PatchOperationSummary
        {
            /// <summary>
            /// Obtiene o establece la cantidad de ejecutables modificados en esta corrida.
            /// </summary>
            public int ModifiedCount { get; set; }

            /// <summary>
            /// Obtiene o establece la cantidad de ejecutables que ya estaban parcheados.
            /// </summary>
            public int AlreadyPatchedCount { get; set; }

            /// <summary>
            /// Obtiene o establece la cantidad de ejecutables esperados que no se encontraron.
            /// </summary>
            public int MissingCount { get; set; }

            /// <summary>
            /// Obtiene o establece la cantidad de ejecutables cuyo estado no pudo determinarse.
            /// </summary>
            public int UnknownCount { get; set; }

            /// <summary>
            /// Obtiene o establece la cantidad de ejecutables restaurados desde backup.
            /// </summary>
            public int RestoredCount { get; set; }

            /// <summary>
            /// Obtiene o establece la cantidad de restauraciones imposibles por falta de backup.
            /// </summary>
            public int BackupMissingCount { get; set; }

            /// <summary>
            /// Obtiene o establece la cantidad de operaciones bloqueadas por falta de permisos de escritura.
            /// </summary>
            public int WriteDeniedCount { get; set; }
        }

        private enum ExecutableState
        {
            Missing,
            Unpatched,
            Patched,
            Unknown
        }
    }
}




