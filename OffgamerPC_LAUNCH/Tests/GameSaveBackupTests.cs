using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace OffgamerPC_LAUNCH.Tests
{
    public class GameSaveBackupTests
    {
        private static LauncherSettingsService CreateIsolatedSettingsService()
        {
            var settingsPath = Path.Combine(
                Path.GetTempPath(),
                "OffgamerPC_LAUNCH.Tests",
                Guid.NewGuid().ToString("N"),
                "launcher-settings.json");
            return new LauncherSettingsService(settingsPath, synchronizeWindowsStartup: false);
        }

        [Fact]
        public async Task MonitorGameSessionAsync_SimulatesTermination_TriggersBackup()
        {
            // Setup directories
            var tempSteamPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var tempInstallDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var tempSavePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var tempBackupDest = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(tempSteamPath);
            Directory.CreateDirectory(tempInstallDir);
            Directory.CreateDirectory(tempSavePath);
            Directory.CreateDirectory(tempBackupDest);

            // Create a fake save file so there is something to back up
            File.WriteAllText(Path.Combine(tempSavePath, "save.dat"), "save data");

            // Copy cmd.exe as our dummy game executable
            var dummyExePath = Path.Combine(tempInstallDir, "dummygame.exe");
            File.Copy(@"C:\Windows\System32\cmd.exe", dummyExePath);

            var settingsService = CreateIsolatedSettingsService();
            var settings = settingsService.Load();
            
            var appId = "TestMonitorAppId";
            var gameName = "TestMonitorGame";
            var steamId = "76561198000000001";

            settings.GameSavePaths[appId] = tempSavePath;
            settings.GlobalBackupDestination = tempBackupDest;
            settingsService.Save(settings);

            var logMock = new TestLauncherLogService();
            var backupService = new GameSaveBackupService(settingsService, logMock);

            // Construct coordinator
            var detectionService = new FakeSteamGameDetectionService();
            var accountService = new FakeSteamAccountService();
            var offlineLaunchService = new FakeOfflineLaunchService();
            var userDataService = new GameUserDataService(null, settingsService);

            var coordinator = new GameLaunchCoordinatorService(
                detectionService,
                accountService,
                offlineLaunchService,
                settingsService,
                userDataService,
                logMock,
                backupService
            );

            // Start the dummy game process (which runs ping for 30s to keep it alive)
            var process = Process.Start(new ProcessStartInfo(dummyExePath, "/c ping -n 30 127.0.0.1") { CreateNoWindow = true });
            Assert.NotNull(process);

            try
            {
                // Invoke private MonitorGameSessionAsync via reflection
                var method = coordinator.GetType().GetMethod("MonitorGameSessionAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.NotNull(method);

                var monitorTask = (Task)method.Invoke(coordinator, new object[] { tempSteamPath, steamId, appId, gameName, tempInstallDir });
                Assert.NotNull(monitorTask);

                // Wait 17 seconds to ensure the 15-second delay in MonitorGameSessionAsync finishes and it detects the running process
                await Task.Delay(TimeSpan.FromSeconds(17));

                // Terminate (kill) the process to simulate game closure
                if (!process.HasExited)
                {
                    process.Kill();
                }

                // Await the monitoring task to complete
                await monitorTask;

                // Assert that the backup was triggered and zip was created
                var expectedFolder = Path.Combine(tempBackupDest, gameName);
                Assert.True(Directory.Exists(expectedFolder));

                var zipFiles = Directory.GetFiles(expectedFolder, "*.zip");
                Assert.Single(zipFiles);
            }
            finally
            {
                try { if (!process.HasExited) process.Kill(); } catch { }
                try { Directory.Delete(tempSteamPath, true); } catch { }
                try { Directory.Delete(tempInstallDir, true); } catch { }
                try { Directory.Delete(tempSavePath, true); } catch { }
                try { Directory.Delete(tempBackupDest, true); } catch { }
            }
        }

        [Fact]
        public void BackupGameSave_CreatesZipInCorrectGameFolder()
        {
            var tempSaveDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var tempBackupDest = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(tempSaveDir);
            Directory.CreateDirectory(tempBackupDest);

            File.WriteAllText(Path.Combine(tempSaveDir, "save1.dat"), "content1");
            File.WriteAllText(Path.Combine(tempSaveDir, "save2.dat"), "content2");

            var settingsService = CreateIsolatedSettingsService();
            var settings = settingsService.Load();
            var appId = "TestAppId_123";
            var gameName = "TestGameName";
            settings.GameSavePaths[appId] = tempSaveDir;
            settings.GlobalBackupDestination = tempBackupDest;
            settingsService.Save(settings);

            var logMock = new TestLauncherLogService();
            var backupService = new GameSaveBackupService(settingsService, logMock);

            backupService.BackupGameSave(appId, gameName);

            var expectedFolder = Path.Combine(tempBackupDest, gameName);
            Assert.True(Directory.Exists(expectedFolder));

            var zipFiles = Directory.GetFiles(expectedFolder, "*.zip");
            Assert.Single(zipFiles);
            Assert.Contains($"{gameName}_Backup_", Path.GetFileName(zipFiles[0]));

            Directory.Delete(tempSaveDir, true);
            Directory.Delete(tempBackupDest, true);
        }

        [Fact]
        public void BackupGameSave_Rotation_KeepsMaxBackups()
        {
            var tempSaveDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var tempBackupDest = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(tempSaveDir);
            Directory.CreateDirectory(tempBackupDest);

            File.WriteAllText(Path.Combine(tempSaveDir, "save.dat"), "content");

            var settingsService = CreateIsolatedSettingsService();
            var settings = settingsService.Load();
            var appId = "TestAppId_Rot";
            var gameName = "TestGameRot";
            settings.GameSavePaths[appId] = tempSaveDir;
            settings.GlobalBackupDestination = tempBackupDest;
            settings.MaxBackupsPerGame = 3;
            settingsService.Save(settings);

            var logMock = new TestLauncherLogService();
            var backupService = new GameSaveBackupService(settingsService, logMock);

            var expectedFolder = Path.Combine(tempBackupDest, gameName);
            Directory.CreateDirectory(expectedFolder);

            // Pre-populate with 5 fake backup zips with descending write times
            for (int i = 0; i < 5; i++)
            {
                var filePath = Path.Combine(expectedFolder, $"{gameName}_Backup_2026-07-10_10-00-0{i}.zip");
                File.WriteAllText(filePath, "fake zip content");
                File.SetLastWriteTimeUtc(filePath, DateTime.UtcNow.AddMinutes(i));
            }

            // Perform backup. Rotation should keep the newly created backup + 2 newest fake ones (total 3)
            backupService.BackupGameSave(appId, gameName);

            var zipFiles = Directory.GetFiles(expectedFolder, "*.zip");
            Assert.Equal(3, zipFiles.Length);

            Directory.Delete(tempSaveDir, true);
            Directory.Delete(tempBackupDest, true);
        }

        [Fact]
        public async Task ProcessWebMessageInternalAsync_UpdateGameSavePath_UpdatesSettings()
        {
            var settingsService = CreateIsolatedSettingsService();
            var logMock = new TestLauncherLogService();
            var backupService = new GameSaveBackupService(settingsService, logMock);
            var detectionService = new FakeSteamGameDetectionService();

            // Create window object without calling constructor
            var window = (MainWindow)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MainWindow));
            
            // Set required private fields using reflection
            SetPrivateField(window, "_launcherSettingsService", settingsService);
            SetPrivateField(window, "_gameSaveBackupService", backupService);
            SetPrivateField(window, "_gameService", detectionService);
            SetPrivateField(window, "_gameScanLock", new object());

            var settings = settingsService.Load();
            var appId = "TestAppWebIPC";
            settings.GameSavePaths.Remove(appId);
            settingsService.Save(settings);

            var msg = new JObject
            {
                ["appId"] = appId,
                ["savePath"] = "C:\\CustomSavePathFromIPC"
            };

            await window.ProcessWebMessageInternalAsync("updateGameSavePath", msg);

            var reloaded = settingsService.Load();
            Assert.Equal("C:\\CustomSavePathFromIPC", reloaded.GameSavePaths[appId]);
        }

        private void SetPrivateField(object obj, string fieldName, object value)
        {
            var field = obj.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.NotNull(field);
            field.SetValue(obj, value);
        }

        private class TestLauncherLogService : ILauncherLogService
        {
            public string LogFilePath => string.Empty;
            public event Action<string, string>? MessageLogged { add { } remove { } }
            public void Log(string source, string message) { }
            public void LogRange(string source, IEnumerable<string> messages) { }
        }

        private class FakeSteamGameDetectionService : ISteamGameDetectionService
        {
            public GameDetectionResult GetInstalledGames(string steamPath)
            {
                return new GameDetectionResult
                {
                    Success = true,
                    Games = new List<GameModel>()
                };
            }
        }

        private class FakeSteamAccountService : ISteamAccountService
        {
            public IReadOnlyList<SteamAccountModel> GetAccounts(string steamPath)
            {
                return new List<SteamAccountModel>();
            }
            public SteamAccountModel? GetAccountBySteamId(string steamPath, string steamId)
            {
                return null;
            }
        }

        private class FakeOfflineLaunchService : IOfflineLaunchService
        {
            public Task<LaunchExecutionResult> OpenManualLoginAsync(string steamPath, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new LaunchExecutionResult { Success = true });
            }
            public Task<LaunchExecutionResult> SwitchAccountAndLaunchAsync(string steamPath, SteamAccountModel account, string appId, string gameName, bool offline, int personaState = -1, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new LaunchExecutionResult { Success = true });
            }
            public Task<LaunchExecutionResult> RepairOfflineAccountStateAsync(string steamPath, SteamAccountModel account, RepairLevel repairLevel, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new LaunchExecutionResult { Success = true });
            }
        }
    }
}
