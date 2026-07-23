using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class BackupSyncServiceTests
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
        public void Test_SavingAndLoadingNewSettingsProperties()
        {
            var service = CreateIsolatedSettingsService();
            // Load current, modify sync settings
            var settings = service.Load();
            
            settings.BackupSyncEnabled = true;
            settings.BackupSyncProvider = "gdrive";
            settings.BackupSyncLocalPath = @"C:\MockLocalPath";
            settings.BackupSyncClientId = "mock-client-id";
            settings.BackupSyncClientSecret = "mock-client-secret";
            settings.BackupSyncRefreshToken = "mock-refresh-token";
            settings.BackupSyncFolderId = "mock-folder-id";

            service.Save(settings);

            // Reload and verify
            var reloaded = service.Load();
            Assert.True(reloaded.BackupSyncEnabled);
            Assert.Equal("gdrive", reloaded.BackupSyncProvider);
            Assert.Equal(@"C:\MockLocalPath", reloaded.BackupSyncLocalPath);
            Assert.Equal("mock-client-id", reloaded.BackupSyncClientId);
            Assert.Equal("mock-client-secret", reloaded.BackupSyncClientSecret);
            Assert.Equal("mock-refresh-token", reloaded.BackupSyncRefreshToken);
            Assert.Equal("mock-folder-id", reloaded.BackupSyncFolderId);
        }

        [Fact]
        public async Task Test_LocalNasCopyOfZipFile()
        {
            var logMock = new FakeLauncherLogService();
            var settingsService = CreateIsolatedSettingsService();
            
            // Configure local NAS
            var settings = settingsService.Load();
            settings.BackupSyncEnabled = true;
            settings.BackupSyncProvider = "local_nas";
            
            var testTempDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestBackups_LocalNas");
            var mockNasDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MockNas");
            
            Directory.CreateDirectory(testTempDir);
            Directory.CreateDirectory(mockNasDir);
            
            settings.BackupSyncLocalPath = mockNasDir;
            settingsService.Save(settings);

            // Create a dummy VDF file to back up
            var mockSteamVdfRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MockSteamVdfRoot");
            Directory.CreateDirectory(mockSteamVdfRoot);
            
            var timestamp = "20260709_160000_123";
            var mockLoginUsers = Path.Combine(LauncherPaths.SteamVdfBackupsRoot, $"loginusers_{timestamp}.vdf");
            var mockConfig = Path.Combine(LauncherPaths.SteamVdfBackupsRoot, $"config_{timestamp}.vdf");

            Directory.CreateDirectory(LauncherPaths.SteamVdfBackupsRoot);
            await File.WriteAllTextAsync(mockLoginUsers, "loginusers data");
            await File.WriteAllTextAsync(mockConfig, "config data");

            try
            {
                var syncService = new BackupSyncService(settingsService, logMock);
                await syncService.SyncSteamVdfBackupAsync(timestamp);

                // Verify the zip was copied to NAS path
                var expectedZip = Path.Combine(mockNasDir, $"steam_vdf_{timestamp}.zip");
                Assert.True(File.Exists(expectedZip));
            }
            finally
            {
                if (File.Exists(mockLoginUsers)) File.Delete(mockLoginUsers);
                if (File.Exists(mockConfig)) File.Delete(mockConfig);
                if (Directory.Exists(testTempDir)) Directory.Delete(testTempDir, true);
                if (Directory.Exists(mockNasDir)) Directory.Delete(mockNasDir, true);
            }
        }

        [Fact]
        public async Task Test_GDriveOAuth2AndRestUploads()
        {
            var logMock = new FakeLauncherLogService();
            var settingsService = CreateIsolatedSettingsService();

            var settings = settingsService.Load();
            settings.BackupSyncEnabled = true;
            settings.BackupSyncProvider = "gdrive";
            settings.BackupSyncClientId = "cid";
            settings.BackupSyncClientSecret = "csec";
            settings.BackupSyncRefreshToken = "rtok";
            settings.BackupSyncFolderId = "fold-id";
            settingsService.Save(settings);

            var timestamp = "20260709_170000_456";
            var mockLoginUsers = Path.Combine(LauncherPaths.SteamVdfBackupsRoot, $"loginusers_{timestamp}.vdf");
            var mockConfig = Path.Combine(LauncherPaths.SteamVdfBackupsRoot, $"config_{timestamp}.vdf");

            Directory.CreateDirectory(LauncherPaths.SteamVdfBackupsRoot);
            await File.WriteAllTextAsync(mockLoginUsers, "loginusers data");
            await File.WriteAllTextAsync(mockConfig, "config data");

            // Mock HttpMessageHandler to intercept OAuth2 token call and Drive API calls
            var handlerMock = new MockHttpMessageHandler();
            
            // 1. OAuth token response
            handlerMock.AddResponse("https://oauth2.googleapis.com/token", new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(new JObject { ["access_token"] = "mock-access-token" }.ToString())
            });

            // 2. Folder verification response (returns OK)
            handlerMock.AddResponse("https://www.googleapis.com/drive/v3/files/fold-id", new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(new JObject { ["id"] = "fold-id" }.ToString())
            });

            // 3. Metadata POST response
            handlerMock.AddResponse("https://www.googleapis.com/drive/v3/files", new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(new JObject { ["id"] = "new-file-id" }.ToString())
            });

            // 4. Content PATCH response
            handlerMock.AddResponse("https://www.googleapis.com/upload/drive/v3/files/new-file-id?uploadType=media", new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}")
            });

            var httpClient = new HttpClient(handlerMock);

            try
            {
                var syncService = new BackupSyncService(settingsService, logMock, httpClient);
                await syncService.SyncSteamVdfBackupAsync(timestamp);

                // Verify that requests were made
                Assert.True(handlerMock.RequestCount > 0);
            }
            finally
            {
                if (File.Exists(mockLoginUsers)) File.Delete(mockLoginUsers);
                if (File.Exists(mockConfig)) File.Delete(mockConfig);
            }
        }

        private class FakeLauncherLogService : ILauncherLogService
        {
            public string LogFilePath => "";
            public event Action<string, string>? MessageLogged { add { } remove { } }
            public void Log(string source, string message) { }
            public void LogRange(string source, System.Collections.Generic.IEnumerable<string> messages) { }
        }

        private class MockHttpMessageHandler : HttpMessageHandler
        {
            private readonly System.Collections.Generic.Dictionary<string, HttpResponseMessage> _responses = new();
            public int RequestCount { get; private set; }

            public void AddResponse(string url, HttpResponseMessage response)
            {
                _responses[url] = response;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                var url = request.RequestUri?.ToString() ?? string.Empty;
                
                // Try exact match or starting match
                foreach (var kvp in _responses)
                {
                    if (url.StartsWith(kvp.Key))
                    {
                        return Task.FromResult(kvp.Value);
                    }
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }
        }
    }
}
