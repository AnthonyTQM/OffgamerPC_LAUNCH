using System;
using System.IO;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Gestiona respaldos, restauraciones y copias de userdata por juego y por cuenta de Steam.
    /// </summary>
    public class GameUserDataService
    {
        private const long SteamId64Offset = 76561197960265728;

        private readonly IBackupSyncService _backupSyncService;
        private readonly LauncherSettingsService _settingsService;

        public GameUserDataService() : this(null, null)
        {
        }

        public GameUserDataService(IBackupSyncService backupSyncService, LauncherSettingsService settingsService)
        {
            _backupSyncService = backupSyncService;
            _settingsService = settingsService;
        }

        /// <summary>
        /// Crea un respaldo del userdata actual de una cuenta para un juego concreto.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId de la cuenta.</param>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="gameName">Nombre visible del juego.</param>
        /// <returns>Resultado detallado de la operacion.</returns>
        public GameUserDataOperationResult BackupGameData(string steamPath, string steamId, string appId, string gameName)
        {
            var result = CreateResult();
            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (!TryResolveGameUserDataPath(steamPath, steamId, appId, out var sourcePath, out var errorMessage))
                {
                    result.Message = errorMessage;
                    Log(errorMessage);
                    return result;
                }

                if (!Directory.Exists(sourcePath))
                {
                    result.Message = $"No se encontraron datos guardados para {BuildGameLabel(gameName, appId)} en la cuenta seleccionada.";
                    Log(result.Message);
                    return result;
                }

                var latestBackupPath = GetLatestBackupPath(steamId, appId);
                ReplaceDirectory(sourcePath, latestBackupPath);

                result.Success = true;
                result.SourcePath = sourcePath;
                result.TargetPath = latestBackupPath;
                result.Message = $"Se respaldo userdata para {BuildGameLabel(gameName, appId)}.";
                Log($"Backup created from {sourcePath} to {latestBackupPath}.");

                if (_backupSyncService != null && _settingsService != null)
                {
                    var settings = _settingsService.Load();
                    if (settings.BackupSyncEnabled)
                    {
                        Task.Run(async () =>
                        {
                            try
                            {
                                await _backupSyncService.SyncGameUserDataAsync(steamId, appId);
                            }
                            catch (Exception ex)
                            {
                                Log($"Failed to run background userdata backup sync: {ex.Message}");
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                result.Message = $"No se pudo respaldar userdata: {ex.Message}";
                Log(result.Message);
            }

            return result;
        }

        /// <summary>
        /// Restaura el ultimo respaldo conocido de userdata para una cuenta y juego concretos.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId de la cuenta.</param>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="gameName">Nombre visible del juego.</param>
        /// <returns>Resultado detallado de la operacion.</returns>
        public GameUserDataOperationResult RestoreGameData(string steamPath, string steamId, string appId, string gameName)
        {
            var result = CreateResult();
            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (!TryResolveGameUserDataPath(steamPath, steamId, appId, out var targetPath, out var errorMessage))
                {
                    result.Message = errorMessage;
                    Log(errorMessage);
                    return result;
                }

                var latestBackupPath = GetLatestBackupPath(steamId, appId);
                if (!Directory.Exists(latestBackupPath))
                {
                    result.Message = $"No hay un respaldo guardado para {BuildGameLabel(gameName, appId)} en esa cuenta.";
                    Log(result.Message);
                    return result;
                }

                if (Directory.Exists(targetPath))
                {
                    var rollbackPath = GetRollbackPath(steamId, appId);
                    ReplaceDirectory(targetPath, rollbackPath);
                    Log($"Current userdata moved to rollback folder {rollbackPath}.");
                }

                ReplaceDirectory(latestBackupPath, targetPath);

                result.Success = true;
                result.SourcePath = latestBackupPath;
                result.TargetPath = targetPath;
                result.Message = $"Se restauro userdata para {BuildGameLabel(gameName, appId)}.";
                Log($"Backup restored from {latestBackupPath} to {targetPath}.");
            }
            catch (Exception ex)
            {
                result.Message = $"No se pudo restaurar userdata: {ex.Message}";
                Log(result.Message);
            }

            return result;
        }

        /// <summary>
        /// Copia userdata desde una cuenta origen hacia una cuenta destino para un mismo juego.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="sourceSteamId">SteamId de origen.</param>
        /// <param name="targetSteamId">SteamId de destino.</param>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="gameName">Nombre visible del juego.</param>
        /// <returns>Resultado detallado de la operacion.</returns>
        public GameUserDataOperationResult CopyGameData(string steamPath, string sourceSteamId, string targetSteamId, string appId, string gameName)
        {
            var result = CreateResult();
            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (!TryResolveGameUserDataPath(steamPath, sourceSteamId, appId, out var sourcePath, out var sourceError))
                {
                    result.Message = sourceError;
                    Log(sourceError);
                    return result;
                }

                if (!TryResolveGameUserDataPath(steamPath, targetSteamId, appId, out var targetPath, out var targetError))
                {
                    result.Message = targetError;
                    Log(targetError);
                    return result;
                }

                if (!Directory.Exists(sourcePath))
                {
                    result.Message = $"La cuenta origen no tiene userdata para {BuildGameLabel(gameName, appId)}.";
                    Log(result.Message);
                    return result;
                }

                if (Directory.Exists(targetPath))
                {
                    var rollbackPath = GetRollbackPath(targetSteamId, appId);
                    ReplaceDirectory(targetPath, rollbackPath);
                    Log($"Destination userdata moved to rollback folder {rollbackPath}.");
                }

                ReplaceDirectory(sourcePath, targetPath);

                result.Success = true;
                result.SourcePath = sourcePath;
                result.TargetPath = targetPath;
                result.Message = $"Se copio userdata para {BuildGameLabel(gameName, appId)} entre cuentas.";
                Log($"Userdata copied from {sourcePath} to {targetPath}.");
            }
            catch (Exception ex)
            {
                result.Message = $"No se pudo copiar userdata: {ex.Message}";
                Log(result.Message);
            }

            return result;
        }

        private static GameUserDataOperationResult CreateResult()
        {
            LauncherPaths.EnsureDirectories();
            Directory.CreateDirectory(LauncherPaths.UserDataBackupsRoot);
            return new GameUserDataOperationResult();
        }

        private static bool TryResolveGameUserDataPath(string steamPath, string steamId, string appId, out string path, out string errorMessage)
        {
            path = string.Empty;
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
            {
                errorMessage = "No se pudo localizar la carpeta principal de Steam.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(appId))
            {
                errorMessage = "Falta el AppID del juego para ubicar userdata.";
                return false;
            }

            var steamId32 = TryConvertToSteamId32(steamId);
            if (string.IsNullOrEmpty(steamId32))
            {
                errorMessage = "El SteamID de la cuenta no es valido para userdata.";
                return false;
            }

            path = Path.Combine(steamPath, "userdata", steamId32, appId.Trim());
            return true;
        }

        private static string GetLatestBackupPath(string steamId, string appId)
        {
            return Path.Combine(GetBackupRoot(steamId, appId), "latest");
        }

        private static string GetRollbackPath(string steamId, string appId)
        {
            return Path.Combine(GetBackupRoot(steamId, appId), "rollback");
        }

        private static string GetBackupRoot(string steamId, string appId)
        {
            var steamId32 = TryConvertToSteamId32(steamId);
            var safeSteamId = string.IsNullOrWhiteSpace(steamId32) ? "unknown" : steamId32;
            return Path.Combine(LauncherPaths.UserDataBackupsRoot, safeSteamId, SanitizePathSegment(appId));
        }

        private static void ReplaceDirectory(string sourcePath, string targetPath)
        {
            if (Directory.Exists(targetPath))
            {
                Directory.Delete(targetPath, recursive: true);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
            CopyDirectory(sourcePath, targetPath);
        }

        private static void CopyDirectory(string sourcePath, string targetPath)
        {
            var sourceDirectory = new DirectoryInfo(sourcePath);
            if (!sourceDirectory.Exists)
            {
                throw new DirectoryNotFoundException($"Source directory was not found: {sourcePath}");
            }

            Directory.CreateDirectory(targetPath);

            foreach (var file in sourceDirectory.GetFiles())
            {
                file.CopyTo(Path.Combine(targetPath, file.Name), overwrite: true);
            }

            foreach (var directory in sourceDirectory.GetDirectories())
            {
                CopyDirectory(directory.FullName, Path.Combine(targetPath, directory.Name));
            }
        }

        private static string TryConvertToSteamId32(string steamId64)
        {
            if (!long.TryParse(steamId64, out var parsedSteamId64) || parsedSteamId64 <= SteamId64Offset)
            {
                return string.Empty;
            }

            return (parsedSteamId64 - SteamId64Offset).ToString();
        }

        private static string BuildGameLabel(string gameName, string appId)
        {
            return string.IsNullOrWhiteSpace(gameName)
                ? $"AppID {appId}"
                : $"{gameName} (AppID {appId})";
        }

        private static string SanitizePathSegment(string value)
        {
            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(invalidChar, '_');
            }

            return string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim();
        }
    }
}
