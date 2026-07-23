using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using OffgamerPC_LAUNCH.Services;
using OffgamerPC_LAUNCH.UbisoftOffline.Models;

namespace OffgamerPC_LAUNCH.UbisoftOffline.Services
{
    /// <summary>
    /// Orquesta el modo offline de Ubisoft Connect modificando configuracion local, procesos y firewall.
    /// </summary>
    public sealed class UbisoftOfflineService : IUbisoftOfflineService
    {
        private const string FirewallRuleName = "Block_Ubisoft_AC_TKR";
        private const int MaxLogEntries = 120;

        private readonly object _sync = new();
        private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };
        private readonly List<UbisoftOfflineLogEntryModel> _logs = new();
        private readonly System.Timers.Timer _monitorTimer;
        private readonly ISystemFirewallService _firewallService;

        private UbisoftOfflineConfigModel _config;
        private UbisoftOfflineSessionModel _session;
        private bool _disposed;

        /// <summary>
        /// Inicializa el modulo Ubisoft Offline cargando configuracion, sesion previa y temporizador de monitoreo con dependencias predeterminadas.
        /// </summary>
        public UbisoftOfflineService() : this(new SystemFirewallService())
        {
        }

        /// <summary>
        /// Inicializa el modulo Ubisoft Offline cargando configuracion, sesion previa y temporizador de monitoreo especificando el servicio de firewall.
        /// </summary>
        public UbisoftOfflineService(ISystemFirewallService firewallService)
        {
            _firewallService = firewallService ?? throw new ArgumentNullException(nameof(firewallService));
            LauncherPaths.EnsureDirectories();

            _config = LoadConfig();
            _session = LoadState();
            _monitorTimer = new System.Timers.Timer
            {
                AutoReset = true,
                Enabled = false
            };
            _monitorTimer.Elapsed += (_, _) => MonitorTimerTick();

            ApplyRuntimeConfig();
            EnsureSessionPaths();

            WriteLog("Aplicacion iniciada.");
            if (_session.OfflineActive)
            {
                _monitorTimer.Start();
                WriteLog("Se recupero una sesion offline previa.", "WARN");
            }
            else if (GetRecoveryArtifacts().HasArtifacts)
            {
                WriteLog("Se detectaron restos de una sesion previa. Usa Restaurar / recuperar.", "WARN");
            }
        }

        /// <summary>
        /// Se dispara cuando cambia el estado del modulo y la UI debe refrescar.
        /// </summary>
        public event EventHandler? StateChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo Ubisoft Offline.
        /// </summary>
        /// <returns>Snapshot listo para el frontend.</returns>
        public UbisoftOfflineSnapshotModel GetSnapshot()
        {
            lock (_sync)
            {
                return BuildSnapshot();
            }
        }

        /// <summary>
        /// Activa el modo offline de Ubisoft Connect usando configuracion local y bloqueo de firewall.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public UbisoftOfflineCommandResult ActivateOfflineMode()
        {
            UbisoftOfflineCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();

                if (_session.OfflineActive)
                {
                    WriteLog("La sesion offline ya esta activa.", "WARN");
                    result = new UbisoftOfflineCommandResult("warning", "La sesion offline ya esta activa.");
                }
                else if (GetRecoveryArtifacts().HasArtifacts)
                {
                    result = new UbisoftOfflineCommandResult("error", "Hay restos de una sesion anterior. Usa primero Restaurar / recuperar.");
                }
                else
                {
                    _session = CreateDefaultSession();
                    EnsureSessionPaths();
                    var restoreNeeded = false;

                    try
                    {
                        WriteLog("Preparando sesion offline de Ubisoft.");
                        // Primero se cambia la configuracion persistida y despues se bloquea el ejecutable
                        // de Ubisoft Connect para que el lanzador no reestablezca red durante la sesion.
                        EnableUbisoftOffline();
                        restoreNeeded = true;
                        BlockUbisoftConnect();

                        _session.OfflineActive = true;
                        _session.AwaitingGameStart = true;
                        _session.GameDetected = false;
                        _session.CurrentGame = null;
                        _session.LastActivatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        SaveState();

                        _monitorTimer.Start();
                        WriteLog("Modo offline activado.");
                        result = new UbisoftOfflineCommandResult("success", "Modo offline activado.");
                    }
                    catch (Exception ex)
                    {
                        WriteLog(ex.Message, "ERROR");

                        if (restoreNeeded)
                        {
                            try
                            {
                                RestoreConnectionCore(allowPartial: true, silent: true);
                            }
                            catch (Exception restoreError)
                            {
                                WriteLog($"La recuperacion parcial fallo: {restoreError.Message}", "ERROR");
                            }
                        }

                        result = new UbisoftOfflineCommandResult("error", ex.Message);
                    }
                }
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Restaura la conectividad y los archivos alterados por una sesion offline previa.
        /// </summary>
        /// <param name="allowPartial">Permite limpiar restos aunque la sesion no este marcada como activa.</param>
        /// <param name="silent">Reduce mensajes pensados para restauraciones automaticas.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public UbisoftOfflineCommandResult RestoreConnection(bool allowPartial = false, bool silent = false)
        {
            UbisoftOfflineCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();
                result = RestoreConnectionCore(allowPartial, silent);
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Guarda la configuracion editable del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        public UbisoftOfflineCommandResult SaveConfiguration(UbisoftOfflineConfigModel config)
        {
            UbisoftOfflineCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();

                var titles = NormalizePatterns(config?.GameTitlePatterns, new UbisoftOfflineConfigModel().GameTitlePatterns);
                var processes = NormalizePatterns(config?.GameProcessPatterns, new UbisoftOfflineConfigModel().GameProcessPatterns);

                if (titles.Count == 0 && processes.Count == 0)
                {
                    return new UbisoftOfflineCommandResult("error", "Debes dejar al menos un titulo o un proceso para el monitor.");
                }

                _config = new UbisoftOfflineConfigModel
                {
                    GameTitlePatterns = titles,
                    GameProcessPatterns = processes,
                    AutoRestoreOnClose = config?.AutoRestoreOnClose ?? true,
                    MonitorIntervalSec = Math.Clamp(config?.MonitorIntervalSec ?? 4, 2, 30)
                };

                SaveConfig();
                ApplyRuntimeConfig();
                WriteLog("Configuracion guardada.");
                result = new UbisoftOfflineCommandResult("success", "Configuracion guardada.");
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public UbisoftOfflineCommandResult ResetConfiguration()
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                _config = new UbisoftOfflineConfigModel();
                SaveConfig();
                ApplyRuntimeConfig();
                WriteLog("Configuracion restaurada.");
            }

            RaiseStateChanged();
            return new UbisoftOfflineCommandResult("success", "Configuracion restaurada.");
        }

        /// <summary>
        /// Registra una nueva pasada de diagnostico del entorno.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public UbisoftOfflineCommandResult RunDiagnostics()
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                WriteLog("Diagnostico actualizado.");

                bool svcRunning = _firewallService.IsFirewallServiceRunning();
                bool profEnabled = _firewallService.AreActiveProfilesEnabled();

                if (!svcRunning)
                {
                    WriteLog("El servicio de Firewall de Windows (MpsSvc) no esta en ejecucion.", "ERROR");
                }
                if (!profEnabled)
                {
                    WriteLog("Los perfiles activos del Firewall de Windows estan desactivados.", "WARN");
                }
            }

            RaiseStateChanged();
            return new UbisoftOfflineCommandResult("info", "Diagnostico actualizado.");
        }

        /// <summary>
        /// Ejecuta una deteccion puntual para validar los patrones de titulos y procesos configurados.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        public UbisoftOfflineCommandResult TestDetection()
        {
            UbisoftOfflineCommandResult result;

            lock (_sync)
            {
                ThrowIfDisposed();

                var game = GetTrackedGameProcess();
                if (game is null)
                {
                    WriteLog("Prueba de deteccion sin coincidencias.", "WARN");
                    result = new UbisoftOfflineCommandResult("warning", "No hubo coincidencias con los patrones actuales.");
                }
                else
                {
                    WriteLog($"Prueba de deteccion correcta: {game.Value.DisplayName} [{game.Value.ProcessName}].");
                    result = new UbisoftOfflineCommandResult("success", $"Deteccion correcta: {game.Value.DisplayName} [{game.Value.ProcessName}]");
                }
            }

            RaiseStateChanged();
            return result;
        }

        /// <summary>
        /// Libera el temporizador interno y evita accesos posteriores al modulo.
        /// </summary>
        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _monitorTimer.Stop();
                _monitorTimer.Dispose();
            }
        }

        private UbisoftOfflineConfigModel LoadConfig()
        {
            var loaded = ReadJson<UbisoftOfflineConfigModel>(LauncherPaths.UbisoftOfflineConfigFilePath) ?? new UbisoftOfflineConfigModel();
            loaded.GameTitlePatterns = NormalizePatterns(loaded.GameTitlePatterns, new UbisoftOfflineConfigModel().GameTitlePatterns);
            loaded.GameProcessPatterns = NormalizePatterns(loaded.GameProcessPatterns, new UbisoftOfflineConfigModel().GameProcessPatterns);
            loaded.MonitorIntervalSec = Math.Clamp(loaded.MonitorIntervalSec, 2, 30);

            if (!File.Exists(LauncherPaths.UbisoftOfflineConfigFilePath))
            {
                WriteJson(LauncherPaths.UbisoftOfflineConfigFilePath, loaded);
            }

            return loaded;
        }

        private UbisoftOfflineSessionModel LoadState()
        {
            var loaded = ReadJson<UbisoftOfflineSessionModel>(LauncherPaths.UbisoftOfflineSessionFilePath) ?? CreateDefaultSession();
            if (string.IsNullOrWhiteSpace(loaded.UbiSettingsFile) || !File.Exists(loaded.UbiSettingsFile))
            {
                loaded.UbiSettingsFile = ResolveUbisoftSettingsFile();
            }

            loaded.FirewallRuleExpected |= loaded.OfflineActive;
            loaded.ActiveGameTitlePatterns ??= new List<string>();
            loaded.ActiveGameProcessPatterns ??= new List<string>();

            return loaded;
        }

        private void SaveConfig()
        {
            WriteJson(LauncherPaths.UbisoftOfflineConfigFilePath, _config);
        }

        private void SaveState()
        {
            if (_session.OfflineActive ||
                _session.FirewallRuleExpected ||
                File.Exists(_session.UbiBackup ?? string.Empty))
            {
                WriteJson(LauncherPaths.UbisoftOfflineSessionFilePath, _session);
            }
            else
            {
                ClearStateFile();
            }
        }

        private void ClearStateFile()
        {
            if (File.Exists(LauncherPaths.UbisoftOfflineSessionFilePath))
            {
                File.Delete(LauncherPaths.UbisoftOfflineSessionFilePath);
            }
        }

        private static T? ReadJson<T>(string path)
        {
            if (!File.Exists(path))
            {
                return default;
            }

            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path));
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return default;
            }
        }

        private void WriteJson<T>(string path, T data)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(data, _jsonOptions);
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }

        private static List<string> NormalizePatterns(IEnumerable<string>? source, IEnumerable<string> defaults)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var values = new List<string>();

            foreach (var item in source ?? defaults)
            {
                var trimmed = (item ?? string.Empty).Trim();
                if (trimmed.Length == 0 || !set.Add(trimmed))
                {
                    continue;
                }

                values.Add(trimmed);
            }

            return values.Count == 0 ? defaults.ToList() : values;
        }

        private UbisoftOfflineSessionModel CreateDefaultSession()
        {
            return new UbisoftOfflineSessionModel
            {
                UbiSettingsFile = ResolveUbisoftSettingsFile()
            };
        }

        private static string GetDefaultUbisoftSettingsFile()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Ubisoft Game Launcher",
                "settings.yml");
        }

        private static string GetAlternateUbisoftSettingsFile()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Ubisoft Game Launcher",
                "settings.yaml");
        }

        private static string ResolveUbisoftSettingsFile()
        {
            var yml = GetDefaultUbisoftSettingsFile();
            if (File.Exists(yml))
            {
                return yml;
            }

            var yaml = GetAlternateUbisoftSettingsFile();
            if (File.Exists(yaml))
            {
                return yaml;
            }

            return yml;
        }

        private void ApplyRuntimeConfig()
        {
            _monitorTimer.Interval = Math.Max(2, _config.MonitorIntervalSec) * 1000;
        }

        private UbisoftOfflineSnapshotModel BuildSnapshot()
        {
            var ubisoft = GetUbisoftContext();
            var recovery = GetRecoveryArtifacts();
            var game = GetTrackedGameProcess();
            var ruleActive = _session.FirewallRuleExpected;

            bool firewallServiceRunning = _firewallService.IsFirewallServiceRunning();
            bool activeProfilesEnabled = _firewallService.AreActiveProfilesEnabled();
            bool firewallActive = firewallServiceRunning && activeProfilesEnabled;

            var canRecover = _session.OfflineActive || recovery.HasArtifacts;

            return new UbisoftOfflineSnapshotModel
            {
                Config = CloneConfig(_config),
                Banner = CreateBanner(recovery),
                LastActivatedAt = string.IsNullOrWhiteSpace(_session.LastActivatedAt) ? "Nunca" : _session.LastActivatedAt!,
                CurrentGame = game is null ? "No detectado" : $"{game.Value.DisplayName} [{game.Value.ProcessName}]",
                OfflineActive = _session.OfflineActive,
                FirewallActive = firewallActive,
                RecoveryPending = recovery.HasArtifacts,
                CanActivate = !_session.OfflineActive && !recovery.HasArtifacts,
                CanRestore = canRecover,
                RestoreButtonLabel = _session.OfflineActive ? "Restaurar conexion" : recovery.HasArtifacts ? "Restaurar / recuperar" : "Restaurar conexion",
                StateRows = new List<UbisoftOfflineStateItemModel>
                {
                    new()
                    {
                        Component = "Sesion",
                        Status = _session.OfflineActive ? "Activa" : recovery.HasArtifacts ? "Pendiente" : "Lista",
                        Detail = _session.OfflineActive ? "Sesion offline cargada." : recovery.HasArtifacts ? recovery.Description : "Sin restos pendientes.",
                        Tone = _session.OfflineActive ? "accent" : recovery.HasArtifacts ? "warning" : "success"
                    },
                    new()
                    {
                        Component = "Ubisoft",
                        Status = ubisoft.ExeExists && ubisoft.SettingsExists ? "Detectado" : "Falta",
                        Detail = ubisoft.ExeExists && ubisoft.SettingsExists ? ubisoft.SettingsFile : "No se encontro Ubisoft Connect completo.",
                        Tone = ubisoft.ExeExists && ubisoft.SettingsExists ? "success" : "danger"
                    },
                    new()
                    {
                        Component = "Regla Firewall",
                        Status = ruleActive ? "Activo" : "Libre",
                        Detail = ruleActive ? "Ubisoft Connect esta bloqueado." : "Sin bloqueo activo.",
                        Tone = ruleActive ? "warning" : "success"
                    },
                    new()
                    {
                        Component = "Monitor",
                        Status = _session.OfflineActive ? "Activo" : "Espera",
                        Detail = $"Revision cada {_config.MonitorIntervalSec}s.",
                        Tone = "neutral"
                    },
                    new()
                    {
                        Component = "Juego",
                        Status = game is null ? "Sin juego" : "Detectado",
                        Detail = game is null ? "Sin coincidencias ahora mismo." : $"{game.Value.DisplayName} [{game.Value.ProcessName}]",
                        Tone = game is null ? "neutral" : "accent"
                    }
                },
                Diagnostics = new List<UbisoftOfflineStateItemModel>
                {
                    new()
                    {
                        Component = "Ubisoft",
                        Status = ubisoft.ExeExists && ubisoft.SettingsExists ? "OK" : "ERROR",
                        Detail = ubisoft.ExeExists && ubisoft.SettingsExists ? "Instalacion detectada" : "Falta Ubisoft o settings",
                        Tone = ubisoft.ExeExists && ubisoft.SettingsExists ? "success" : "danger"
                    },
                    new()
                    {
                        Component = "Servicio Firewall",
                        Status = firewallServiceRunning ? "OK" : "ERROR",
                        Detail = firewallServiceRunning ? "Servicio MpsSvc en ejecucion" : "Servicio MpsSvc detenido",
                        Tone = firewallServiceRunning ? "success" : "danger"
                    },
                    new()
                    {
                        Component = "Perfiles Firewall",
                        Status = activeProfilesEnabled ? "OK" : "ERROR",
                        Detail = activeProfilesEnabled ? "Perfiles activos habilitados" : "Perfiles activos desactivados",
                        Tone = activeProfilesEnabled ? "success" : "danger"
                    },
                    new()
                    {
                        Component = "Regla Bloqueo",
                        Status = ruleActive ? "ACTIVO" : "LIBRE",
                        Detail = ruleActive ? "Hay regla de bloqueo" : "No hay regla activa",
                        Tone = ruleActive ? "warning" : "success"
                    },
                    new()
                    {
                        Component = "Recuperacion",
                        Status = recovery.HasArtifacts ? "ATENCION" : "LIMPIO",
                        Detail = recovery.Description,
                        Tone = recovery.HasArtifacts ? "warning" : "success"
                    }
                },
                Logs = CloneLogs()
            };
        }

        private UbisoftOfflineStatusCardModel CreateBanner(RecoveryArtifacts recovery)
        {
            if (_session.OfflineActive)
            {
                return new UbisoftOfflineStatusCardModel
                {
                    Title = "Ubisoft Offline activo",
                    Detail = "Ubisoft Connect esta bloqueado hasta que restaures la conexion o cierres el juego detectado.",
                    Tone = "accent"
                };
            }

            if (recovery.HasArtifacts)
            {
                return new UbisoftOfflineStatusCardModel
                {
                    Title = "Recuperacion pendiente",
                    Detail = recovery.Description,
                    Tone = "warning"
                };
            }

            var ubisoft = GetUbisoftContext();
            if (!ubisoft.ExeExists || !ubisoft.SettingsExists)
            {
                return new UbisoftOfflineStatusCardModel
                {
                    Title = "Ubisoft no detectado",
                    Detail = "No se encontro una instalacion completa de Ubisoft Connect.",
                    Tone = "danger"
                };
            }

            return new UbisoftOfflineStatusCardModel
            {
                Title = "Listo para activar",
                Detail = "Ubisoft Connect esta disponible para aplicar el modo offline cuando lo necesites.",
                Tone = "success"
            };
        }

        private static UbisoftOfflineConfigModel CloneConfig(UbisoftOfflineConfigModel config)
        {
            return new UbisoftOfflineConfigModel
            {
                GameTitlePatterns = config.GameTitlePatterns.ToList(),
                GameProcessPatterns = config.GameProcessPatterns.ToList(),
                AutoRestoreOnClose = config.AutoRestoreOnClose,
                MonitorIntervalSec = config.MonitorIntervalSec
            };
        }

        private List<UbisoftOfflineLogEntryModel> CloneLogs()
        {
            return _logs
                .Select(entry => new UbisoftOfflineLogEntryModel
                {
                    Timestamp = entry.Timestamp,
                    Level = entry.Level,
                    Message = entry.Message
                })
                .ToList();
        }

        private UbisoftContext GetUbisoftContext()
        {
            var installDir = GetLocalMachineString(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher", "InstallDir")
                ?? GetLocalMachineString(@"SOFTWARE\Ubisoft\Launcher", "InstallDir");

            var settingsFile = ResolveUbisoftSettingsFile();
            var backupFile = $"{settingsFile}.ac_tkr.bak";
            var exePath = installDir is null ? null : Path.Combine(installDir, "upc.exe");

            return new UbisoftContext(
                installDir,
                exePath,
                exePath is not null && File.Exists(exePath),
                settingsFile,
                File.Exists(settingsFile),
                backupFile,
                File.Exists(backupFile));
        }

        private static string? GetLocalMachineString(string subKeyPath, string name)
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                    using var subKey = baseKey.OpenSubKey(subKeyPath);
                    if (subKey?.GetValue(name) is string value && !string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
            }

            return null;
        }

        private void EnsureSessionPaths()
        {
            var ubisoft = GetUbisoftContext();
            _session.UbiSettingsFile = ubisoft.SettingsFile;
            _session.UbiBackup = ubisoft.BackupFile;
            _session.UbiExe ??= ubisoft.ExePath;
        }

        private RecoveryArtifacts GetRecoveryArtifacts()
        {
            var ubisoft = GetUbisoftContext();
            var parts = new List<string>();

            if (File.Exists(LauncherPaths.UbisoftOfflineSessionFilePath))
            {
                parts.Add("archivo de sesion");
            }

            if (_session.FirewallRuleExpected)
            {
                parts.Add("regla de firewall");
            }

            if (ubisoft.BackupExists)
            {
                parts.Add("backup de Ubisoft");
            }

            return new RecoveryArtifacts(
                parts.Count > 0,
                parts.Count > 0 ? string.Join(", ", parts) : "Sin restos pendientes.");
        }

        private void RunFirewallCommand(string arguments, string failureMessage, bool allowMissingRule = false)
        {
            // Si el launcher ya es admin ejecuta netsh oculto; si no, solicita elevacion puntual solo para este paso.
            var result = IsCurrentProcessElevated()
                ? RunHiddenProcess("netsh", arguments)
                : RunElevatedProcess("netsh", arguments);

            if (result.ExitCode == 0)
            {
                return;
            }

            if (allowMissingRule)
            {
                var combined = (result.Output + Environment.NewLine + result.Error).Trim();
                if (combined.Contains("No rules match", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            throw new InvalidOperationException(ComposeFirewallFailureMessage(failureMessage, result));
        }

        private void DeleteUbisoftFirewallRuleIfPresent(string failureMessage)
        {
            if (!FirewallRuleExists(FirewallRuleName))
            {
                WriteLog("No habia regla previa de firewall para Ubisoft Connect.");
                return;
            }

            try
            {
                RunFirewallCommand(
                    $"advfirewall firewall delete rule name=\"{FirewallRuleName}\"",
                    failureMessage,
                    allowMissingRule: true);
            }
            catch (InvalidOperationException) when (!FirewallRuleExists(FirewallRuleName))
            {
                WriteLog("La regla de firewall ya no existia al intentar quitarla.", "WARN");
                return;
            }

            if (FirewallRuleExists(FirewallRuleName))
            {
                throw new InvalidOperationException($"{failureMessage} La regla sigue activa despues del comando.");
            }

            WriteLog("Regla previa de firewall eliminada.");
        }

        private static bool FirewallRuleExists(string ruleName)
        {
            var result = RunHiddenProcess("netsh", $"advfirewall firewall show rule name=\"{ruleName}\"");
            if (result.ExitCode == 0)
            {
                return true;
            }

            var details = (result.Output + Environment.NewLine + result.Error).Trim();
            if (IsMissingFirewallRuleMessage(details))
            {
                return false;
            }

            throw new InvalidOperationException(ComposeFirewallFailureMessage("No se pudo consultar la regla del firewall de Ubisoft Connect.", result));
        }

        private static bool IsMissingFirewallRuleMessage(string details)
        {
            return details.Contains("No rules match", StringComparison.OrdinalIgnoreCase) ||
                   details.Contains("Ninguna regla coincide", StringComparison.OrdinalIgnoreCase);
        }

        private static string ComposeFirewallFailureMessage(string failureMessage, ProcessResult result)
        {
            var details = string.Join(
                " ",
                new[]
                {
                    result.Output?.Trim(),
                    result.Error?.Trim()
                }.Where(value => !string.IsNullOrWhiteSpace(value)));

            if (result.ExitCode == 1223)
            {
                return $"{failureMessage} Se cancelo la autorizacion de administrador.";
            }

            if (details.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                details.IndexOf("Acceso denegado", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return $"{failureMessage} Windows rechazo la operacion por permisos de administrador.";
            }

            if (!string.IsNullOrWhiteSpace(details))
            {
                return $"{failureMessage} Detalle: {details}";
            }

            return failureMessage;
        }

        private static bool IsCurrentProcessElevated()
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        private static ProcessResult RunElevatedProcess(string fileName, string arguments)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                });

                if (process == null)
                {
                    return new ProcessResult(-1, string.Empty, "No se pudo iniciar el proceso elevado.");
                }

                process.WaitForExit();
                return new ProcessResult(process.ExitCode, string.Empty, string.Empty);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return new ProcessResult(1223, string.Empty, ex.Message);
            }
        }

        private void EnableUbisoftOffline()
        {
            WriteLog("Actualizando settings.yml de Ubisoft Connect.");
            var ubisoft = GetUbisoftContext();
            _session.UbiSettingsFile = ubisoft.SettingsFile;
            _session.UbiBackup = ubisoft.BackupFile;
            SaveState();

            if (!File.Exists(ubisoft.SettingsFile))
            {
                WriteLog("No se encontro settings.yml/settings.yaml; la preparacion de Ubisoft fue parcial.", "WARN");
                return;
            }

            _session.UbiBackup = BackupFileOnce(ubisoft.SettingsFile);
            var lines = File.ReadAllLines(ubisoft.SettingsFile, Encoding.UTF8)
                .Select(line =>
                {
                    var trimmed = line.Trim();
                    // Solo se altera la linea online: true para mantener intacto el resto del archivo de Ubisoft.
                    return string.Equals(trimmed, "online: true", StringComparison.OrdinalIgnoreCase)
                        ? line.Replace("true", "false", StringComparison.OrdinalIgnoreCase)
                        : line;
                })
                .ToArray();

            File.WriteAllText(ubisoft.SettingsFile, string.Join(Environment.NewLine, lines), new UTF8Encoding(false));
            SaveState();
            WriteLog("Configuracion de Ubisoft actualizada.");
        }

        private void BlockUbisoftConnect(bool closeProcess = true)
        {
            WriteLog(closeProcess
                ? "Cerrando Ubisoft Connect y creando regla de firewall."
                : "Creando regla de firewall para Ubisoft Connect sin cerrar el juego.");
            if (closeProcess)
            {
                StopProcessQuietly("upc");
            }

            var ubisoft = GetUbisoftContext();

            if (string.IsNullOrWhiteSpace(ubisoft.InstallDir) || !ubisoft.ExeExists || string.IsNullOrWhiteSpace(ubisoft.ExePath))
            {
                throw new InvalidOperationException("No se pudo encontrar Ubisoft Connect completo en el sistema.");
            }

            _session.UbiExe = ubisoft.ExePath;
            DeleteUbisoftFirewallRuleIfPresent("No se pudo limpiar la regla previa del firewall para Ubisoft Connect.");
            RunFirewallCommand(
                $"advfirewall firewall add rule name=\"{FirewallRuleName}\" dir=out action=block program=\"{ubisoft.ExePath}\"",
                "No se pudo crear la regla del firewall para Ubisoft Connect.");

            _session.FirewallRuleExpected = true;
            SaveState();
            WriteLog("Firewall aplicado sobre Ubisoft Connect.");
        }

        private UbisoftOfflineCommandResult RestoreConnectionCore(bool allowPartial, bool silent)
        {
            EnsureSessionPaths();
            var recovery = GetRecoveryArtifacts();

            if (!_session.OfflineActive && !allowPartial && !recovery.HasArtifacts)
            {
                WriteLog("No hay sesion activa ni restos para recuperar.", "WARN");
                return new UbisoftOfflineCommandResult("warning", "No hay sesion activa ni restos para recuperar.");
            }

            WriteLog("Restaurando configuracion original.");
            DeleteUbisoftFirewallRuleIfPresent("No se pudo quitar la regla del firewall para Ubisoft Connect.");
            _session.FirewallRuleExpected = false;

            if (!string.IsNullOrWhiteSpace(_session.UbiBackup) &&
                File.Exists(_session.UbiBackup) &&
                !string.IsNullOrWhiteSpace(_session.UbiSettingsFile))
            {
                // La restauracion mueve el backup sobre settings.yml/settings.yaml para volver exactamente
                // al estado previo a la activacion offline.
                File.Move(_session.UbiBackup, _session.UbiSettingsFile, true);
                WriteLog("Configuracion de Ubisoft restaurada.");
            }

            var lastActivated = _session.LastActivatedAt;
            _session = CreateDefaultSession();
            _session.LastActivatedAt = lastActivated;
            _monitorTimer.Stop();
            ClearStateFile();

            if (!silent)
            {
                WriteLog("Restauracion completada.");
            }

            return new UbisoftOfflineCommandResult("success", silent ? "Conexion restaurada." : "Restauracion completada.");
        }

        private void MonitorTimerTick()
        {
            var shouldRaise = false;

            lock (_sync)
            {
                if (_disposed || !_session.OfflineActive)
                {
                    return;
                }

                try
                {
                    var game = GetTrackedGameProcess();
                    if (game is not null)
                    {
                        _session.CurrentGame = game.Value.DisplayName;
                        if (_session.AwaitingGameStart || !_session.GameDetected)
                        {
                            _session.AwaitingGameStart = false;
                            _session.GameDetected = true;
                            SaveState();
                            WriteLog($"Juego detectado: {game.Value.DisplayName} [{game.Value.ProcessName}].");
                        }

                        shouldRaise = true;
                    }
                    else if (_session.GameDetected)
                    {
                        WriteLog("El juego se cerro. Restaurando conexion automaticamente.");
                        RestoreConnectionCore(allowPartial: false, silent: true);
                        shouldRaise = true;
                    }
                    else
                    {
                        shouldRaise = true;
                    }
                }
                catch (Exception ex)
                {
                    WriteLog(ex.Message, "ERROR");
                    shouldRaise = true;
                }
            }

            if (shouldRaise)
            {
                RaiseStateChanged();
            }
        }

        private GameMatch? GetTrackedGameProcess()
        {
            var activeTitlePatterns = _session.ActiveGameTitlePatterns ?? new List<string>();
            var activeProcessPatterns = _session.ActiveGameProcessPatterns ?? new List<string>();
            var titlePatterns = activeTitlePatterns.Count > 0 ? activeTitlePatterns : _config.GameTitlePatterns;
            var processPatterns = activeProcessPatterns.Count > 0 ? activeProcessPatterns : _config.GameProcessPatterns;

            foreach (var process in Process.GetProcesses().OrderBy(entry => entry.ProcessName))
            {
                try
                {
                    var title = process.MainWindowTitle ?? string.Empty;
                    if (ContainsAny(title, titlePatterns) || ContainsAny(process.ProcessName, processPatterns))
                    {
                        var displayName = string.IsNullOrWhiteSpace(title) ? process.ProcessName : title;
                        return new GameMatch(process.ProcessName, displayName);
                    }
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
                finally
                {
                    process.Dispose();
                }
            }

            return null;
        }

        private static bool ContainsAny(string text, IEnumerable<string> patterns)
        {
            foreach (var pattern in patterns)
            {
                if (!string.IsNullOrWhiteSpace(pattern) && text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string? BackupFileOnce(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return null;
            }

            var backupPath = $"{filePath}.ac_tkr.bak";
            if (!File.Exists(backupPath))
            {
                File.Copy(filePath, backupPath, overwrite: true);
            }

            return backupPath;
        }

        private static void StopProcessQuietly(string processName)
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        private static ProcessResult RunHiddenProcess(string fileName, string arguments)
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            return new ProcessResult(process.ExitCode, output, error);
        }

        private void WriteLog(string message, string level = "INFO")
        {
            _logs.Add(new UbisoftOfflineLogEntryModel
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                Level = level,
                Message = message
            });

            if (_logs.Count > MaxLogEntries)
            {
                _logs.RemoveRange(0, _logs.Count - MaxLogEntries);
            }
        }

        private void RaiseStateChanged()
        {
            if (_disposed)
            {
                return;
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        private readonly record struct UbisoftContext(
            string? InstallDir,
            string? ExePath,
            bool ExeExists,
            string SettingsFile,
            bool SettingsExists,
            string BackupFile,
            bool BackupExists);

        private readonly record struct RecoveryArtifacts(bool HasArtifacts, string Description);

        private readonly record struct GameMatch(string ProcessName, string DisplayName);

        private readonly record struct ProcessResult(int ExitCode, string Output, string Error);
    }
}
