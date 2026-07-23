using System;
using System.IO;
using System.Linq;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SteamVdfBackupServiceTests
    {
        [Fact]
        public void CreateBackup_SavesCorrectFiles()
        {
            var tempSteamPath = CreateTempSteamRoot();
            var tempBackupPath = CreateTempDirectory();

            try
            {
                // Create mock primary files
                File.WriteAllText(Path.Combine(tempSteamPath, "config", "loginusers.vdf"), "mock loginusers data");
                File.WriteAllText(Path.Combine(tempSteamPath, "config", "config.vdf"), "mock config data");

                var backupService = new SteamVdfBackupService(tempBackupPath);

                backupService.CreateBackup(tempSteamPath);

                var backupFiles = Directory.GetFiles(tempBackupPath, "*.vdf");
                Assert.Equal(2, backupFiles.Length);

                Assert.Contains(backupFiles, f => Path.GetFileName(f).StartsWith("loginusers_"));
                Assert.Contains(backupFiles, f => Path.GetFileName(f).StartsWith("config_"));
            }
            finally
            {
                CleanupDirectory(tempSteamPath);
                CleanupDirectory(tempBackupPath);
            }
        }

        [Fact]
        public void GetBackups_ReturnsBackupsInDescendingOrder()
        {
            var tempBackupPath = CreateTempDirectory();

            try
            {
                // Pre-populate with dummy backups at specific timestamps
                // Format: prefix_yyyyMMdd_HHmmss_fff.vdf
                File.WriteAllText(Path.Combine(tempBackupPath, "loginusers_20260709_120000_100.vdf"), "data");
                File.WriteAllText(Path.Combine(tempBackupPath, "config_20260709_120000_100.vdf"), "data");

                File.WriteAllText(Path.Combine(tempBackupPath, "loginusers_20260709_130000_200.vdf"), "data");
                File.WriteAllText(Path.Combine(tempBackupPath, "config_20260709_130000_200.vdf"), "data");

                var backupService = new SteamVdfBackupService(tempBackupPath);

                var backups = backupService.GetBackups();

                Assert.Equal(2, backups.Count);
                // Should be sorted descending by timestamp
                Assert.Equal("20260709_130000_200", backups[0].Timestamp);
                Assert.Equal("20260709_120000_100", backups[1].Timestamp);

                Assert.True(backups[0].HasLoginUsers);
                Assert.True(backups[0].HasConfig);
            }
            finally
            {
                CleanupDirectory(tempBackupPath);
            }
        }

        [Fact]
        public void RestoreBackup_SuccessfullyRestoresFiles()
        {
            var tempSteamPath = CreateTempSteamRoot();
            var tempBackupPath = CreateTempDirectory();

            try
            {
                var timestamp = "20260709_140000_300";
                File.WriteAllText(Path.Combine(tempBackupPath, $"loginusers_{timestamp}.vdf"), "restored loginusers content");
                File.WriteAllText(Path.Combine(tempBackupPath, $"config_{timestamp}.vdf"), "restored config content");

                var backupService = new SteamVdfBackupService(tempBackupPath);

                bool success = backupService.RestoreBackup(tempSteamPath, timestamp);

                Assert.True(success);

                var activeLoginUsers = Path.Combine(tempSteamPath, "config", "loginusers.vdf");
                var activeLoginUsersLast = Path.Combine(tempSteamPath, "config", "loginusers.vdf_last");
                var activeConfig = Path.Combine(tempSteamPath, "config", "config.vdf");

                Assert.True(File.Exists(activeLoginUsers));
                Assert.True(File.Exists(activeLoginUsersLast));
                Assert.True(File.Exists(activeConfig));

                Assert.Equal("restored loginusers content", File.ReadAllText(activeLoginUsers));
                Assert.Equal("restored loginusers content", File.ReadAllText(activeLoginUsersLast));
                Assert.Equal("restored config content", File.ReadAllText(activeConfig));
            }
            finally
            {
                CleanupDirectory(tempSteamPath);
                CleanupDirectory(tempBackupPath);
            }
        }

        [Fact]
        public void RestoreBackup_DoesNotRestoreMissingFiles()
        {
            var tempSteamPath = CreateTempSteamRoot();
            var tempBackupPath = CreateTempDirectory();

            try
            {
                // Only loginusers backup is present
                var timestamp = "20260709_150000_400";
                File.WriteAllText(Path.Combine(tempBackupPath, $"loginusers_{timestamp}.vdf"), "restored loginusers content");

                var backupService = new SteamVdfBackupService(tempBackupPath);

                bool success = backupService.RestoreBackup(tempSteamPath, timestamp);

                Assert.True(success);

                var activeLoginUsers = Path.Combine(tempSteamPath, "config", "loginusers.vdf");
                var activeConfig = Path.Combine(tempSteamPath, "config", "config.vdf");

                Assert.True(File.Exists(activeLoginUsers));
                Assert.False(File.Exists(activeConfig)); // config remains absent

                Assert.Equal("restored loginusers content", File.ReadAllText(activeLoginUsers));
            }
            finally
            {
                CleanupDirectory(tempSteamPath);
                CleanupDirectory(tempBackupPath);
            }
        }

        private static string CreateTempSteamRoot()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(tempPath, "config"));
            return tempPath;
        }

        private static string CreateTempDirectory()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(tempPath);
            return tempPath;
        }

        private static void CleanupDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
    }
}
