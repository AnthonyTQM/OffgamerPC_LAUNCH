using System;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;

namespace OffgamerPC_LAUNCH.Handlers
{
    public class GameWebHandler
    {
        private readonly IMainWindowContext _context;
        private readonly ISteamGameDetectionService _gameService;
        private readonly IGameActionService _gameActionService;
        private readonly IShortcutService _shortcutService;
        private readonly IGameLaunchFlowService _gameLaunchFlowService;

        public GameWebHandler(
            IMainWindowContext context,
            ISteamGameDetectionService gameService,
            IGameActionService gameActionService,
            IShortcutService shortcutService,
            IGameLaunchFlowService gameLaunchFlowService)
        {
            _context = context;
            _gameService = gameService;
            _gameActionService = gameActionService;
            _shortcutService = shortcutService;
            _gameLaunchFlowService = gameLaunchFlowService;
        }

        public async Task HandleGameLaunchAsync(LaunchRequest request)
        {
            await _gameLaunchFlowService.LaunchGameAsync(request);
        }

        public void OpenFolder(string path)
        {
            _gameActionService.OpenInstallFolder(path);
        }

        public void OpenInSteam(string appId)
        {
            _gameActionService.OpenInSteamLibrary(appId);
        }

        public void CreateShortcut(string name, string appId, string steamId, string accountLabel, string iconPath)
        {
            try
            {
                var targetPath = Environment.ProcessPath;
                if (string.IsNullOrEmpty(targetPath)) return;

                _shortcutService.CreateOfflineLaunchShortcut(name, appId, steamId, accountLabel, iconPath);
                _context.ShowToast($"Se creo el acceso directo para {name} en el escritorio.");
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"Error al crear acceso directo: {ex.Message}");
            }
        }

        public async Task AssignAccountAsync(string appId, string steamId)
        {
            await _gameLaunchFlowService.AssignAccountAndResumeAsync(appId, steamId);
        }

        public async Task ClearAccountAsync(string appId)
        {
            await _gameLaunchFlowService.ClearAccountAsync(appId);
        }

        public async Task HandleDenuvoGameActivationAsync(LaunchRequest request)
        {
            await _gameLaunchFlowService.ActivateDenuvoGameAsync(request);
        }

        public void UninstallGame(string appId, string gameName)
        {
            try
            {
                _context.ShowToast($"Iniciando desinstalacion de {gameName}...");
                if (!_gameActionService.OpenSteamUninstall(appId))
                {
                    _context.ShowLaunchFailure($"No se pudo abrir la desinstalacion de {gameName} en Steam.");
                }
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"Error al desinstalar {gameName}: {ex.Message}");
            }
        }

        public async Task BackupGameUserDataAsync(string appId, string steamId, string gameName)
        {
            await _gameLaunchFlowService.BackupGameUserDataAsync(appId, steamId, gameName);
        }

        public async Task RestoreGameUserDataAsync(string appId, string steamId, string gameName)
        {
            await _gameLaunchFlowService.RestoreGameUserDataAsync(appId, steamId, gameName);
        }

        public async Task CopyGameUserDataAsync(string appId, string sourceSteamId, string targetSteamId, string gameName)
        {
            await _gameLaunchFlowService.CopyGameUserDataAsync(appId, sourceSteamId, targetSteamId, gameName);
        }
    }
}
