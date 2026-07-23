using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class BackgroundAndClockTests
    {
        private sealed class MockArtworkCacheService : IArtworkCacheService
        {
            public string CacheRoot => @"C:\MockCache";
            public string CoverCacheDirectory => @"C:\MockCache\covers";
            public string IconCacheDirectory => @"C:\MockCache\icons";
            public string HostName => "mockcache";

            public string? TryGetCachedCoverPath(string appId) => null;
            public string? TryGetCachedIconPath(string appId) => null;

            public string StoreCoverFromFile(string appId, string sourcePath) => @"C:\MockCache\covers\" + Path.GetFileName(sourcePath);
            public string StoreCoverFromBytes(string appId, byte[] content, string extension) => @"C:\MockCache\covers\" + appId + extension;
            public string GetCoverWebPath(string absolutePath) => "https://mockcache/" + Path.GetFileName(absolutePath);
            public string GetIconOutputPath(string appId) => @"C:\MockCache\icons\" + appId + ".ico";
        }

        private sealed class MockLocalArtworkResolver : ILocalArtworkResolver
        {
            public string ResolvedPath { get; set; } = string.Empty;
            public string ResolveCover(GameArtworkRequest request, Action<string> log) => ResolvedPath;
        }

        private sealed class MockOnlineArtworkResolver : IOnlineArtworkResolver
        {
            public string ResolvedPath { get; set; } = string.Empty;
            public string DownloadCover(string appId, Action<string> log) => ResolvedPath;
        }

        private sealed class MockInstallFolderArtworkResolver : IInstallFolderArtworkResolver
        {
            public InstallFolderArtworkResult Result { get; set; } = new();
            public InstallFolderArtworkResult Scan(string installPath, string gameName, Action<string> log) => Result;
        }

        private sealed class MockGameIconResolverService : IGameIconResolverService
        {
            public string IconPath { get; set; } = string.Empty;
            public string ExecutableCoverPath { get; set; } = string.Empty;

            public string ResolveIcon(GameArtworkRequest request, InstallFolderArtworkResult installAssets, string coverLocalPath, Action<string> log) => IconPath;
            public string CreateCoverFromExecutableIcon(string appId, string executablePath, Action<string> log) => ExecutableCoverPath;
        }

        [Fact]
        public void GameArtworkService_OfflineFallback_ResolvesGracefullyFromInstallFolder()
        {
            // Arrange
            var cache = new MockArtworkCacheService();
            var local = new MockLocalArtworkResolver(); // Returns empty
            var online = new MockOnlineArtworkResolver(); // Returns empty (offline simulate)
            
            // Simulating image found in the install folder
            var installFolder = new MockInstallFolderArtworkResolver
            {
                Result = new InstallFolderArtworkResult
                {
                    BestImagePath = @"C:\Games\GameA\logo.png",
                    PrimaryExecutablePath = @"C:\Games\GameA\game.exe"
                }
            };
            var icon = new MockGameIconResolverService
            {
                IconPath = @"C:\MockCache\icons\123.ico"
            };

            var service = new GameArtworkService(cache, local, online, installFolder, icon);
            var request = new GameArtworkRequest
            {
                AppId = "123",
                GameName = "Offline Game A",
                LibraryPath = @"C:\Games",
                InstallDir = "GameA"
            };

            var logs = new List<string>();

            // Act
            var result = service.Resolve(request, logs.Add);

            // Assert
            Assert.NotNull(result);
            Assert.Contains(@"C:\MockCache\covers\logo.png", result.CoverLocalPath);
            Assert.Equal("https://mockcache/logo.png", result.CoverPath);
            Assert.Equal(@"C:\MockCache\icons\123.ico", result.IconPath);
        }

        [Fact]
        public void GameArtworkService_OfflineAndNoImages_FallsBackToExecutableIcon()
        {
            // Arrange
            var cache = new MockArtworkCacheService();
            var local = new MockLocalArtworkResolver();
            var online = new MockOnlineArtworkResolver();
            var installFolder = new MockInstallFolderArtworkResolver
            {
                Result = new InstallFolderArtworkResult
                {
                    BestImagePath = string.Empty, // No images in install folder
                    PrimaryExecutablePath = @"C:\Games\GameB\game.exe"
                }
            };
            var icon = new MockGameIconResolverService
            {
                ExecutableCoverPath = @"C:\MockCache\covers\generated_123.png",
                IconPath = @"C:\MockCache\icons\123.ico"
            };

            var service = new GameArtworkService(cache, local, online, installFolder, icon);
            var request = new GameArtworkRequest
            {
                AppId = "123",
                GameName = "Offline Game B",
                LibraryPath = @"C:\Games",
                InstallDir = "GameB"
            };

            var logs = new List<string>();

            // Act
            var result = service.Resolve(request, logs.Add);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(@"C:\MockCache\covers\generated_123.png", result.CoverLocalPath);
            Assert.Equal("https://mockcache/generated_123.png", result.CoverPath);
            Assert.Equal("contain", result.CoverFitMode);
        }

        [Fact]
        public void LocalArtworkResolver_HandlesMissingDirectory_Gracefully()
        {
            // Arrange
            var resolver = new LocalArtworkResolver();
            var request = new GameArtworkRequest
            {
                AppId = "99999",
                GameName = "Non Existent Game",
                SteamPath = @"C:\NonExistentSteamPath"
            };
            var logs = new List<string>();

            // Act
            var result = resolver.ResolveCover(request, logs.Add);

            // Assert
            Assert.Equal(string.Empty, result);
        }
    }
}
