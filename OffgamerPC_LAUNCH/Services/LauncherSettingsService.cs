using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Newtonsoft.Json;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Carga, normaliza y persiste la configuracion general del launcher.
    /// </summary>
    public class LauncherSettingsService
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "OffgamerPC Launcher";
        private const string LegacyRunValueName = "OffgamerPC_LAUNCH";
        private readonly object _sync = new();
        private readonly string _settingsFilePath;
        private readonly bool _synchronizeWindowsStartup;

        public LauncherSettingsService()
            : this(LauncherPaths.SettingsFilePath, synchronizeWindowsStartup: true)
        {
        }

        /// <summary>
        /// Crea un almacenamiento aislado. Se usa en pruebas para no tocar datos ni registro del usuario.
        /// </summary>
        public LauncherSettingsService(string settingsFilePath, bool synchronizeWindowsStartup = false)
        {
            if (string.IsNullOrWhiteSpace(settingsFilePath))
            {
                throw new ArgumentException("La ruta de configuracion es obligatoria.", nameof(settingsFilePath));
            }

            _settingsFilePath = Path.GetFullPath(settingsFilePath);
            _synchronizeWindowsStartup = synchronizeWindowsStartup;
        }

        /// <summary>
        /// Carga la configuracion actual desde disco y la sincroniza con el arranque de Windows.
        /// </summary>
        /// <returns>Configuracion lista para la UI.</returns>
        public LauncherSettingsModel Load()
        {
            lock (_sync)
            {
                LauncherPaths.EnsureDirectories();

                try
                {
                    if (!File.Exists(_settingsFilePath))
                    {
                        var defaults = GetDefaultSettings();
                        WriteSettings(defaults);
                        return defaults;
                    }

                    var rawJson = File.ReadAllText(_settingsFilePath);
                    var settings = JsonConvert.DeserializeObject<LauncherSettingsModel>(rawJson) ?? GetDefaultSettings();
                    var normalized = Normalize(settings);
                    if (!AreEquivalent(settings, normalized))
                    {
                        WriteSettings(normalized);
                    }

                    return normalized;
                }
                catch
                {
                    return GetDefaultSettings();
                }
            }
        }

        /// <summary>
        /// Guarda la configuracion recibida y aplica los cambios laterales necesarios.
        /// </summary>
        /// <param name="settings">Configuracion solicitada.</param>
        /// <returns>Configuracion normalizada persistida finalmente.</returns>
        public LauncherSettingsModel Save(LauncherSettingsModel settings)
        {
            lock (_sync)
            {
                var normalized = Normalize(settings);
                WriteSettings(normalized);
                if (_synchronizeWindowsStartup)
                {
                    ApplyWindowsStartup(normalized);
                }
                return normalized;
            }
        }

        private static LauncherSettingsModel GetDefaultSettings()
        {
            return new LauncherSettingsModel
            {
                EnableTray = false,
                CloseToTrayOnClose = false,
                StartWithWindows = false,
                StartMinimizedToTray = false,
                TrayQuickAccountCount = 5,
                DenuvoActivationDelaySeconds = 10,
                EnableEpicSwitcher = false,
                EpicPath = string.Empty,
                EnableEaSwitcher = false,
                EaPath = string.Empty,
                EpicAccounts = new List<string> { "epic_user_1", "epic_user_2" },
                EaAccounts = new List<string> { "ea_user_1", "ea_user_2" },
                ActiveEpicAccount = string.Empty,
                ActiveEaAccount = string.Empty,
                BackupSyncEnabled = false,
                BackupSyncProvider = "gdrive",
                BackupSyncLocalPath = string.Empty,
                BackupSyncClientId = string.Empty,
                BackupSyncClientSecret = string.Empty,
                BackupSyncRefreshToken = string.Empty,
                BackupSyncFolderId = string.Empty,
                GlobalBackupDestination = string.Empty,
                GameSavePaths = new Dictionary<string, string>(),
                MaxBackupsPerGame = 5,
                DenuvoCooldowns = new Dictionary<string, DateTime>()
            };
        }

        private static LauncherSettingsModel Normalize(LauncherSettingsModel settings)
        {
            settings ??= GetDefaultSettings();

            return new LauncherSettingsModel
            {
                EnableTray = settings.EnableTray,
                CloseToTrayOnClose = settings.EnableTray && settings.CloseToTrayOnClose,
                StartWithWindows = settings.StartWithWindows,
                StartMinimizedToTray = settings.EnableTray && settings.StartWithWindows && settings.StartMinimizedToTray,
                TrayQuickAccountCount = Math.Clamp(settings.TrayQuickAccountCount, 3, 10),
                DenuvoActivationDelaySeconds = Math.Clamp(settings.DenuvoActivationDelaySeconds, 1, 120),
                EnableEpicSwitcher = settings.EnableEpicSwitcher,
                EpicPath = settings.EpicPath ?? string.Empty,
                EnableEaSwitcher = settings.EnableEaSwitcher,
                EaPath = settings.EaPath ?? string.Empty,
                EpicAccounts = settings.EpicAccounts ?? new List<string> { "epic_user_1", "epic_user_2" },
                EaAccounts = settings.EaAccounts ?? new List<string> { "ea_user_1", "ea_user_2" },
                ActiveEpicAccount = settings.ActiveEpicAccount ?? string.Empty,
                ActiveEaAccount = settings.ActiveEaAccount ?? string.Empty,
                BackupSyncEnabled = settings.BackupSyncEnabled,
                BackupSyncProvider = settings.BackupSyncProvider ?? "gdrive",
                BackupSyncLocalPath = settings.BackupSyncLocalPath ?? string.Empty,
                BackupSyncClientId = settings.BackupSyncClientId ?? string.Empty,
                BackupSyncClientSecret = settings.BackupSyncClientSecret ?? string.Empty,
                BackupSyncRefreshToken = settings.BackupSyncRefreshToken ?? string.Empty,
                BackupSyncFolderId = settings.BackupSyncFolderId ?? string.Empty,
                GlobalBackupDestination = settings.GlobalBackupDestination ?? string.Empty,
                GameSavePaths = settings.GameSavePaths ?? new Dictionary<string, string>(),
                MaxBackupsPerGame = Math.Clamp(settings.MaxBackupsPerGame, 1, 20),
                DenuvoCooldowns = (settings.DenuvoCooldowns ?? new Dictionary<string, DateTime>())
                    .Where(kvp => kvp.Value > DateTime.Now)
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
            };
        }

        private void WriteSettings(LauncherSettingsModel settings)
        {
            var directory = Path.GetDirectoryName(_settingsFilePath) ??
                throw new InvalidOperationException("La ruta de configuracion no tiene un directorio valido.");
            Directory.CreateDirectory(directory);
            var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
            File.WriteAllText(_settingsFilePath, json);
        }

        private static void ApplyWindowsStartup(LauncherSettingsModel settings)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: true) ??
                                Registry.CurrentUser.CreateSubKey(RunRegistryPath);
                if (key == null)
                {
                    return;
                }

                if (!settings.StartWithWindows)
                {
                    key.DeleteValue(RunValueName, throwOnMissingValue: false);
                    key.DeleteValue(LegacyRunValueName, throwOnMissingValue: false);
                    return;
                }

                var processPath = Environment.ProcessPath ??
                                  Process.GetCurrentProcess().MainModule?.FileName ??
                                  string.Empty;
                if (string.IsNullOrWhiteSpace(processPath) || !File.Exists(processPath))
                {
                    return;
                }

                key.DeleteValue(LegacyRunValueName, throwOnMissingValue: false);
                key.SetValue(RunValueName, $"\"{processPath}\" --tray-startup");
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
            }
        }

        private static bool AreEquivalent(LauncherSettingsModel left, LauncherSettingsModel right)
        {
            return left.EnableTray == right.EnableTray &&
                   left.CloseToTrayOnClose == right.CloseToTrayOnClose &&
                   left.StartWithWindows == right.StartWithWindows &&
                   left.StartMinimizedToTray == right.StartMinimizedToTray &&
                   left.TrayQuickAccountCount == right.TrayQuickAccountCount &&
                   left.DenuvoActivationDelaySeconds == right.DenuvoActivationDelaySeconds &&
                   left.EnableEpicSwitcher == right.EnableEpicSwitcher &&
                   left.EpicPath == right.EpicPath &&
                   left.EnableEaSwitcher == right.EnableEaSwitcher &&
                   left.EaPath == right.EaPath &&
                   System.Linq.Enumerable.SequenceEqual(left.EpicAccounts ?? new List<string>(), right.EpicAccounts ?? new List<string>()) &&
                   System.Linq.Enumerable.SequenceEqual(left.EaAccounts ?? new List<string>(), right.EaAccounts ?? new List<string>()) &&
                   left.ActiveEpicAccount == right.ActiveEpicAccount &&
                   left.ActiveEaAccount == right.ActiveEaAccount &&
                   left.BackupSyncEnabled == right.BackupSyncEnabled &&
                   left.BackupSyncProvider == right.BackupSyncProvider &&
                   left.BackupSyncLocalPath == right.BackupSyncLocalPath &&
                   left.BackupSyncClientId == right.BackupSyncClientId &&
                   left.BackupSyncClientSecret == right.BackupSyncClientSecret &&
                   left.BackupSyncRefreshToken == right.BackupSyncRefreshToken &&
                   left.BackupSyncFolderId == right.BackupSyncFolderId &&
                   left.GlobalBackupDestination == right.GlobalBackupDestination &&
                   left.MaxBackupsPerGame == right.MaxBackupsPerGame &&
                   DictionariesEqual(left.GameSavePaths, right.GameSavePaths) &&
                   CooldownDictionariesEqual(left.DenuvoCooldowns, right.DenuvoCooldowns);
        }

        private static bool DictionariesEqual(Dictionary<string, string> left, Dictionary<string, string> right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null) return false;
            if (left.Count != right.Count) return false;
            foreach (var kvp in left)
            {
                if (!right.TryGetValue(kvp.Key, out var value) || value != kvp.Value)
                    return false;
            }
            return true;
        }

        private static bool CooldownDictionariesEqual(Dictionary<string, DateTime> left, Dictionary<string, DateTime> right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null) return false;
            if (left.Count != right.Count) return false;
            foreach (var kvp in left)
            {
                if (!right.TryGetValue(kvp.Key, out var value) || value != kvp.Value)
                    return false;
            }
            return true;
        }
    }
}
