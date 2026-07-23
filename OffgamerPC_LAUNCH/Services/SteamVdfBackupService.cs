using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Implementación del servicio de respaldos y recuperación para archivos VDF de Steam.
    /// </summary>
    public class SteamVdfBackupService : ISteamVdfBackupService
    {
        private static readonly Regex BackupFileNameRegex = new(
            @"^(?<prefix>loginusers|config)_(?<timestamp>\d{8}_\d{6}_\d{3})\.vdf$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly string _backupRoot;
        private readonly IBackupSyncService _backupSyncService;
        private readonly LauncherSettingsService _settingsService;

        /// <summary>
        /// Inicializa el servicio con la ruta de respaldos configurada por defecto.
        /// </summary>
        public SteamVdfBackupService() : this(LauncherPaths.SteamVdfBackupsRoot, null, null)
        {
        }

        public SteamVdfBackupService(IBackupSyncService backupSyncService, LauncherSettingsService settingsService)
            : this(LauncherPaths.SteamVdfBackupsRoot, backupSyncService, settingsService)
        {
        }

        /// <summary>
        /// Inicializa el servicio con una ruta de respaldos personalizada. Util para pruebas unitarias.
        /// </summary>
        /// <param name="backupRoot">Ruta raíz del directorio de copias de seguridad.</param>
        public SteamVdfBackupService(string backupRoot) : this(backupRoot, null, null)
        {
        }

        public SteamVdfBackupService(string backupRoot, IBackupSyncService backupSyncService, LauncherSettingsService settingsService)
        {
            _backupRoot = backupRoot;
            _backupSyncService = backupSyncService;
            _settingsService = settingsService;
        }

        /// <summary>
        /// Realiza una copia de seguridad de loginusers.vdf y config.vdf a la ruta centralizada de backups.
        /// Ambos archivos se guardan con la misma marca temporal para agruparlos como un punto de control.
        /// </summary>
        public void CreateBackup(string steamPath, Action<string>? log = null)
        {
            try
            {
                Directory.CreateDirectory(_backupRoot);

                var primaryLoginUsers = Path.Combine(steamPath, "config", "loginusers.vdf");
                var primaryConfig = Path.Combine(steamPath, "config", "config.vdf");

                bool hasLoginUsers = File.Exists(primaryLoginUsers);
                bool hasConfig = File.Exists(primaryConfig);

                if (!hasLoginUsers && !hasConfig)
                {
                    log?.Invoke("No VDF files (loginusers.vdf or config.vdf) found to backup.");
                    return;
                }

                // Generar marca temporal única para esta transacción de copia de seguridad
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);

                if (hasLoginUsers)
                {
                    var dest = Path.Combine(_backupRoot, $"loginusers_{timestamp}.vdf");
                    File.Copy(primaryLoginUsers, dest, overwrite: true);
                    log?.Invoke($"Backed up loginusers.vdf to {dest}");
                }

                if (hasConfig)
                {
                    var dest = Path.Combine(_backupRoot, $"config_{timestamp}.vdf");
                    File.Copy(primaryConfig, dest, overwrite: true);
                    log?.Invoke($"Backed up config.vdf to {dest}");
                }

                if (_backupSyncService != null && _settingsService != null)
                {
                    var settings = _settingsService.Load();
                    if (settings.BackupSyncEnabled)
                    {
                        Task.Run(async () =>
                        {
                            try
                            {
                                await _backupSyncService.SyncSteamVdfBackupAsync(timestamp);
                            }
                            catch (Exception ex)
                            {
                                log?.Invoke($"Failed to run background VDF backup sync: {ex.Message}");
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                log?.Invoke($"Failed to create automated VDF backup: {ex.Message}");
            }
        }

        /// <summary>
        /// Obtiene la lista de copias de seguridad de VDF disponibles.
        /// </summary>
        public IReadOnlyList<VdfBackupEntry> GetBackups()
        {
            var backups = new List<VdfBackupEntry>();
            try
            {
                if (!Directory.Exists(_backupRoot))
                {
                    return backups;
                }

                var files = Directory.GetFiles(_backupRoot, "*.vdf");
                var groupedFiles = new Dictionary<string, (bool hasLoginUsers, bool hasConfig)>();

                foreach (var file in files)
                {
                    var fileName = Path.GetFileName(file);
                    var match = BackupFileNameRegex.Match(fileName);
                    if (!match.Success)
                    {
                        continue;
                    }

                    var prefix = match.Groups["prefix"].Value.ToLowerInvariant();
                    var timestamp = match.Groups["timestamp"].Value;

                    if (!groupedFiles.ContainsKey(timestamp))
                    {
                        groupedFiles[timestamp] = (false, false);
                    }

                    var state = groupedFiles[timestamp];
                    if (prefix == "loginusers")
                    {
                        state.hasLoginUsers = true;
                    }
                    else if (prefix == "config")
                    {
                        state.hasConfig = true;
                    }
                    groupedFiles[timestamp] = state;
                }

                foreach (var kvp in groupedFiles)
                {
                    var timestamp = kvp.Key;
                    var state = kvp.Value;

                    var entry = new VdfBackupEntry
                    {
                        Timestamp = timestamp,
                        HasLoginUsers = state.hasLoginUsers,
                        HasConfig = state.hasConfig
                    };

                    // Intenta formatear la marca temporal en una fecha legible para mostrar en la interfaz
                    if (DateTime.TryParseExact(timestamp, "yyyyMMdd_HHmmss_fff",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var parsedDate))
                    {
                        entry.DateTime = parsedDate.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        entry.DateTime = timestamp;
                    }

                    backups.Add(entry);
                }
            }
            catch (Exception)
            {
                // En caso de error de disco o acceso, devolvemos la lista parcial o vacía
            }

            return backups.OrderByDescending(b => b.Timestamp).ToList();
        }

        /// <summary>
        /// Restaura un punto de control específico sobrescribiendo los archivos VDF activos.
        /// </summary>
        public bool RestoreBackup(string steamPath, string timestamp, Action<string>? log = null)
        {
            try
            {
                var backupLoginUsers = Path.Combine(_backupRoot, $"loginusers_{timestamp}.vdf");
                var backupConfig = Path.Combine(_backupRoot, $"config_{timestamp}.vdf");

                var targetLoginUsers = Path.Combine(steamPath, "config", "loginusers.vdf");
                var targetLoginUsersLast = Path.Combine(steamPath, "config", "loginusers.vdf_last");
                var targetConfig = Path.Combine(steamPath, "config", "config.vdf");

                bool restoredAny = false;

                if (File.Exists(backupLoginUsers))
                {
                    // Crear el directorio de destino si no existe
                    var targetDir = Path.GetDirectoryName(targetLoginUsers);
                    if (targetDir != null)
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    File.Copy(backupLoginUsers, targetLoginUsers, overwrite: true);
                    // Sincronizar también con loginusers.vdf_last
                    File.Copy(backupLoginUsers, targetLoginUsersLast, overwrite: true);
                    log?.Invoke($"Restored loginusers.vdf from backup: {backupLoginUsers}");
                    restoredAny = true;
                }

                if (File.Exists(backupConfig))
                {
                    var targetDir = Path.GetDirectoryName(targetConfig);
                    if (targetDir != null)
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    File.Copy(backupConfig, targetConfig, overwrite: true);
                    log?.Invoke($"Restored config.vdf from backup: {backupConfig}");
                    restoredAny = true;
                }

                if (restoredAny)
                {
                    log?.Invoke($"Successfully restored VDF backup point: {timestamp}");
                    return true;
                }

                log?.Invoke($"No backup files found for timestamp: {timestamp}");
                return false;
            }
            catch (Exception ex)
            {
                log?.Invoke($"Failed to restore VDF backup: {ex.Message}");
                return false;
            }
        }
    }
}
