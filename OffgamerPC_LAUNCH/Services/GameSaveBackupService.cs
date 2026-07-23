using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Handlers;

namespace OffgamerPC_LAUNCH.Services
{
    public class GameSaveBackupService
    {
        private readonly LauncherSettingsService _settingsService;
        private readonly ILauncherLogService _logService;

        public GameSaveBackupService(LauncherSettingsService settingsService, ILauncherLogService logService)
        {
            _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
            _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        }

        public string ResolveSavePath(string appId, string gameName, string? steamPath = null, string? steamId = null)
        {
            // 1. Check settings
            var settings = _settingsService.Load();
            if (settings.GameSavePaths != null && settings.GameSavePaths.TryGetValue(appId, out var customPath) && !string.IsNullOrEmpty(customPath))
            {
                return customPath;
            }

            if (string.IsNullOrEmpty(gameName))
            {
                return string.Empty;
            }

            // 2. Search default paths
            var myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            var candidatePaths = new List<string>
            {
                Path.Combine(myDocs, "My Games", gameName),
                Path.Combine(myDocs, gameName),
                Path.Combine(userProfile, "Saved Games", gameName),
                Path.Combine(localAppData, gameName),
                Path.Combine(roamingAppData, gameName),
                Path.Combine(myDocs, "Rockstar Games", gameName),
                Path.Combine(userProfile, "Saved Games", "CD Projekt Red", gameName)
            };

            foreach (var path in candidatePaths)
            {
                if (Directory.Exists(path))
                {
                    return path;
                }
            }

            // 3. Steam userdata fallback
            if (!string.IsNullOrEmpty(steamPath) && !string.IsNullOrEmpty(steamId) && !string.IsNullOrEmpty(appId))
            {
                var steamUserdataPath = Path.Combine(steamPath, "userdata", steamId, appId);
                if (Directory.Exists(steamUserdataPath))
                {
                    return steamUserdataPath;
                }
            }

            return string.Empty;
        }

        public void BackupGameSave(string appId, string gameName, string? steamPath = null, string? steamId = null)
        {
            var resolvedSavePath = ResolveSavePath(appId, gameName, steamPath, steamId);

            if (string.IsNullOrEmpty(resolvedSavePath) || !Directory.Exists(resolvedSavePath))
            {
                _logService.Log("GameSaveBackup", $"Save path for {gameName} (AppID: {appId}) does not exist or was not found: '{resolvedSavePath}'");
                return;
            }

            ShowToast("Iniciando copia de seguridad...");

            var settings = _settingsService.Load();
            var destination = string.IsNullOrWhiteSpace(settings.GlobalBackupDestination) || !Directory.Exists(settings.GlobalBackupDestination)
                ? Path.Combine(LauncherPaths.BackupsRoot, "gamesaves")
                : settings.GlobalBackupDestination;

            // Sanitize gameName for filesystem safety
            var sanitizedGameName = string.Concat(gameName.Split(Path.GetInvalidFileNameChars()));
            var gameBackupDir = Path.Combine(destination, sanitizedGameName);

            try
            {
                Directory.CreateDirectory(gameBackupDir);

                var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                var zipFileName = $"{sanitizedGameName}_Backup_{timestamp}.zip";
                var zipFilePath = Path.Combine(gameBackupDir, zipFileName);

                ZipFile.CreateFromDirectory(resolvedSavePath, zipFilePath);

                ShowToast("Copia de seguridad completada con éxito");
                _logService.Log("GameSaveBackup", $"Successfully backed up save files from '{resolvedSavePath}' to '{zipFilePath}'");

                // Rotate backups
                var zipFiles = Directory.GetFiles(gameBackupDir, "*.zip")
                    .Select(p => new FileInfo(p))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();

                var maxBackups = settings.MaxBackupsPerGame > 0 ? settings.MaxBackupsPerGame : 5;
                if (zipFiles.Count > maxBackups)
                {
                    foreach (var oldFile in zipFiles.Skip(maxBackups))
                    {
                        try
                        {
                            oldFile.Delete();
                        }
                        catch (Exception ex)
                        {
                            _logService.Log("GameSaveBackup", $"Failed to delete old backup {oldFile.FullName}: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ShowToast("Error al realizar la copia de seguridad.");
                _logService.Log("GameSaveBackup", $"Failed to backup save files for {gameName}: {ex.Message}");
            }
        }

        private void ShowToast(string message)
        {
            try
            {
                var context = System.Windows.Application.Current?.MainWindow as IMainWindowContext;
                if (context != null)
                {
                    context.InvokeOnUIThread(() => context.ShowToast(message));
                }
            }
            catch
            {
                // Prevent crash in non-WPF environments (e.g. unit tests)
            }
        }
    }
}
