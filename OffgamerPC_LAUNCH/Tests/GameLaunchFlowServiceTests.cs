using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Handlers;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests;

public sealed class GameLaunchFlowServiceTests
{
    [Fact]
    public async Task AssignAccountAndResumeAsync_PreservesDenuvoActivationRequest()
    {
        using var tempRoot = new TempGameRoot("12345", "Denuvo Game");
        var context = new TestMainWindowContext(tempRoot.SteamPath);
        var coordinator = new RecordingLaunchCoordinator(
            new LaunchExecutionResult
            {
                RequiresAccountSelection = true,
                AppId = "12345",
                GameName = "Denuvo Game",
                Message = "Selecciona cuenta."
            },
            new LaunchExecutionResult
            {
                RequiresAccountSelection = true,
                AppId = "12345",
                GameName = "Denuvo Game",
                Message = "Selecciona cuenta otra vez."
            });
        var service = CreateService(tempRoot, context, coordinator);

        await service.ActivateDenuvoGameAsync(new LaunchRequest
        {
            AppId = "12345",
            ActivateDenuvo = true,
            Offline = false,
            PersonaState = 1,
            UseAssociatedAccount = true,
            Source = "ui"
        });
        await service.AssignAccountAndResumeAsync("12345", "76561198000000001");

        Assert.Equal(2, coordinator.Requests.Count);
        var resumed = coordinator.Requests[1];
        Assert.True(resumed.ActivateDenuvo);
        Assert.False(resumed.Offline);
        Assert.Equal(1, resumed.PersonaState);
        Assert.Equal("76561198000000001", resumed.PreferredSteamId);
        Assert.Equal("denuvo_user", resumed.PreferredAccountName);
    }

    [Fact]
    public async Task AssignAccountAndResumeAsync_PreservesNormalOfflineLaunchRequest()
    {
        using var tempRoot = new TempGameRoot("67890", "Offline Game");
        var context = new TestMainWindowContext(tempRoot.SteamPath);
        var coordinator = new RecordingLaunchCoordinator(
            new LaunchExecutionResult
            {
                RequiresAccountSelection = true,
                AppId = "67890",
                GameName = "Offline Game",
                Message = "Selecciona cuenta."
            },
            new LaunchExecutionResult
            {
                Success = true,
                AppId = "67890",
                GameName = "Offline Game",
                Message = "Juego iniciado offline."
            });
        var service = CreateService(tempRoot, context, coordinator);

        await service.LaunchGameAsync(new LaunchRequest
        {
            AppId = "67890",
            ActivateDenuvo = false,
            Offline = true,
            PersonaState = 0,
            PreferredAccountName = "old_name",
            UseAssociatedAccount = true,
            Source = "shortcut"
        });
        await service.AssignAccountAndResumeAsync("67890", "76561198000000001");

        Assert.Equal(2, coordinator.Requests.Count);
        var resumed = coordinator.Requests[1];
        Assert.False(resumed.ActivateDenuvo);
        Assert.True(resumed.Offline);
        Assert.Equal(0, resumed.PersonaState);
        Assert.Equal("76561198000000001", resumed.PreferredSteamId);
        Assert.Equal("denuvo_user", resumed.PreferredAccountName);
        Assert.Equal("shortcut", resumed.Source);
    }

    private static GameLaunchFlowService CreateService(
        TempGameRoot tempRoot,
        TestMainWindowContext context,
        RecordingLaunchCoordinator coordinator)
    {
        return new GameLaunchFlowService(
            context,
            coordinator,
            new RecordingGameAccountResolver(),
            new TestSteamAccountService(),
            new TestOfflineLaunchService(),
            new TestSteamGameDetectionService(tempRoot.Game),
            new TestInstallFolderArtworkResolver(),
            new GameUserDataService());
    }

    private sealed class TempGameRoot : IDisposable
    {
        public TempGameRoot(string appId, string gameName)
        {
            RootPath = Path.Combine(Path.GetTempPath(), "offgamerpc-tests-" + Guid.NewGuid().ToString("N"));
            SteamPath = Path.Combine(RootPath, "Steam");
            var libraryPath = Path.Combine(RootPath, "Library");
            var installDir = gameName.Replace(" ", string.Empty, StringComparison.Ordinal);
            Directory.CreateDirectory(Path.Combine(libraryPath, "steamapps", "common", installDir));
            Directory.CreateDirectory(SteamPath);
            Game = new GameModel
            {
                AppId = appId,
                Name = gameName,
                LibraryPath = libraryPath,
                InstallDir = installDir
            };
        }

        public string RootPath { get; }
        public string SteamPath { get; }
        public GameModel Game { get; }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }

    private sealed class RecordingLaunchCoordinator : IGameLaunchCoordinatorService
    {
        private readonly Queue<LaunchExecutionResult> _results;

        public RecordingLaunchCoordinator(params LaunchExecutionResult[] results)
        {
            _results = new Queue<LaunchExecutionResult>(results);
        }

        public List<LaunchRequest> Requests { get; } = new();

        public Task<LaunchExecutionResult> LaunchGameAsync(
            string steamPath,
            LaunchRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(Clone(request));
            return Task.FromResult(_results.Dequeue());
        }

        private static LaunchRequest Clone(LaunchRequest request)
        {
            return new LaunchRequest
            {
                AppId = request.AppId,
                GameName = request.GameName,
                Offline = request.Offline,
                PersonaState = request.PersonaState,
                ActivateDenuvo = request.ActivateDenuvo,
                SwitchOnly = request.SwitchOnly,
                UseAssociatedAccount = request.UseAssociatedAccount,
                PreferredSteamId = request.PreferredSteamId,
                PreferredAccountName = request.PreferredAccountName,
                Source = request.Source
            };
        }
    }

    private sealed class TestMainWindowContext : IMainWindowContext
    {
        public TestMainWindowContext(string steamPath)
        {
            SteamPath = steamPath;
        }

        public string? SteamPath { get; }
        public LauncherSettingsModel LauncherSettings { get; } = new();

        public Task<CancellationTokenSource?> AcquireCancellableSteamWorkflowAsync(string busyMessage)
        {
            return Task.FromResult<CancellationTokenSource?>(new CancellationTokenSource());
        }

        public void ReleaseCancellableSteamWorkflow(CancellationTokenSource? cts)
        {
            cts?.Dispose();
        }

        public SteamAccountModel? ResolveAccountOrShowFailure(string steamId, string accountName)
        {
            return new SteamAccountModel { SteamId = steamId, AccountName = accountName };
        }

        public void ShowLaunchFailure(string message)
        {
            throw new InvalidOperationException(message);
        }

        public void ShowToast(string message)
        {
        }

        public void PersistLogs(string source, IEnumerable<string> logs)
        {
        }

        public Task ExecuteUserDataOperationAsync(string logSource, Func<GameUserDataOperationResult> operation)
        {
            operation();
            return Task.CompletedTask;
        }

        public void SendAccountsToWeb(bool silentFailure = false)
        {
        }

        public Task SendGamesToWebAsync()
        {
            return Task.CompletedTask;
        }

        public bool IsSteamRunning()
        {
            return false;
        }

        public void ClearRegistryForRemovedAccount(string accountName, Action<string> log)
        {
        }

        public void PostMessageToWeb(object data)
        {
        }

        public void HandleLauncherCacheResetRequest()
        {
        }

        public void ShowLauncherFromTray()
        {
        }

        public void ShowInformationMessage(string message, string caption)
        {
        }

        public void InvokeOnUIThread(Action action)
        {
            action();
        }
    }

    private sealed class RecordingGameAccountResolver : IGameAccountResolverService
    {
        public void RefreshCache(string? steamPath)
        {
        }

        public (string steamId, string confidence) ResolveAccount(string appId, string manifestText, string steamPath)
        {
            return (string.Empty, "Unknown");
        }

        public void SaveManualAssociation(string appId, string steamId)
        {
        }

        public void ClearManualAssociation(string appId)
        {
        }

        public int ClearManualAssociationsForSteamId(string steamId)
        {
            return 0;
        }
    }

    private sealed class TestSteamAccountService : ISteamAccountService
    {
        public IReadOnlyList<SteamAccountModel> GetAccounts(string steamPath)
        {
            return new[] { CreateAccount() };
        }

        public SteamAccountModel? GetAccountBySteamId(string steamPath, string steamId)
        {
            return CreateAccount();
        }

        private static SteamAccountModel CreateAccount()
        {
            return new SteamAccountModel
            {
                SteamId = "76561198000000001",
                AccountName = "denuvo_user",
                Name = "Denuvo User"
            };
        }
    }

    private sealed class TestOfflineLaunchService : IOfflineLaunchService
    {
        public Task<LaunchExecutionResult> OpenManualLoginAsync(
            string steamPath,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new LaunchExecutionResult { Success = true });
        }

        public Task<LaunchExecutionResult> SwitchAccountAndLaunchAsync(
            string steamPath,
            SteamAccountModel account,
            string appId,
            string gameName,
            bool offline,
            int personaState = -1,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new LaunchExecutionResult { Success = true });
        }

        public Task<LaunchExecutionResult> RepairOfflineAccountStateAsync(
            string steamPath,
            SteamAccountModel account,
            RepairLevel repairLevel,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new LaunchExecutionResult { Success = true });
        }
    }

    private sealed class TestSteamGameDetectionService : ISteamGameDetectionService
    {
        private readonly GameModel _game;

        public TestSteamGameDetectionService(GameModel game)
        {
            _game = game;
        }

        public GameDetectionResult GetInstalledGames(string steamPath)
        {
            return new GameDetectionResult
            {
                Success = true,
                Games = new List<GameModel> { _game }
            };
        }
    }

    private sealed class TestInstallFolderArtworkResolver : IInstallFolderArtworkResolver
    {
        public InstallFolderArtworkResult Scan(string installPath, string gameName, Action<string> log)
        {
            return new InstallFolderArtworkResult { InstallPath = installPath };
        }
    }
}
