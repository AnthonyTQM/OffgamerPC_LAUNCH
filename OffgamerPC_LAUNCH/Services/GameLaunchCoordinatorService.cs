using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Orquesta la resolucion de juego y cuenta antes de delegar el workflow fragil de Steam al servicio especializado.
    /// </summary>
    public class GameLaunchCoordinatorService : IGameLaunchCoordinatorService
    {
        private readonly ISteamGameDetectionService _gameDetectionService;
        private readonly ISteamAccountService _steamAccountService;
        private readonly IOfflineLaunchService _offlineLaunchService;
        private readonly LauncherSettingsService _settingsService;
        private readonly GameUserDataService _userDataService;
        private readonly ILauncherLogService _logger;
        private readonly GameSaveBackupService _gameSaveBackupService;

        /// <summary>
        /// Inicializa el coordinador con los servicios necesarios para detectar juegos, resolver cuentas y ejecutar Steam.
        /// </summary>
        /// <param name="gameDetectionService">Servicio que enumera juegos instalados.</param>
        /// <param name="steamAccountService">Servicio que expone las cuentas locales de Steam.</param>
        /// <param name="offlineLaunchService">Servicio que ejecuta el cambio de cuenta y lanzamiento real.</param>
        /// <param name="settingsService">Servicio de configuración del launcher.</param>
        /// <param name="userDataService">Servicio de userdata.</param>
        public GameLaunchCoordinatorService(
            ISteamGameDetectionService gameDetectionService,
            ISteamAccountService steamAccountService,
            IOfflineLaunchService offlineLaunchService,
            LauncherSettingsService settingsService,
            GameUserDataService userDataService,
            ILauncherLogService logger,
            GameSaveBackupService gameSaveBackupService)
        {
            _gameDetectionService = gameDetectionService;
            _steamAccountService = steamAccountService;
            _offlineLaunchService = offlineLaunchService;
            _settingsService = settingsService;
            _userDataService = userDataService;
            _logger = logger;
            _gameSaveBackupService = gameSaveBackupService;
        }

        /// <summary>
        /// Ejecuta el lanzamiento de un juego resolviendo antes la metadata faltante y la cuenta objetivo.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="request">Solicitud de lanzamiento o cambio de cuenta.</param>
        /// <param name="cancellationToken">Token para cancelar el workflow si aparece una solicitud nueva.</param>
        /// <returns>Resultado consolidado del proceso.</returns>
        public async Task<LaunchExecutionResult> LaunchGameAsync(string steamPath, LaunchRequest request, CancellationToken cancellationToken = default)
        {
            var result = new LaunchExecutionResult
            {
                AppId = request.AppId,
                GameName = request.GameName
            };

            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            if (string.IsNullOrWhiteSpace(steamPath))
            {
                result.Message = "No se pudo localizar Steam en este equipo.";
                Log(result.Message);
                return result;
            }

            if (string.IsNullOrWhiteSpace(request.AppId))
            {
                result.Message = "La solicitud de inicio no incluye un AppID válido.";
                Log(result.Message);
                return result;
            }

            var detectedGame = default(GameModel);
            if (string.IsNullOrWhiteSpace(request.PreferredSteamId) || string.IsNullOrWhiteSpace(request.GameName))
            {
                // Cuando el request viene incompleto, se recalcula desde el catalogo detectado para no depender
                // de datos obsoletos retenidos por la UI o por accesos directos generados anteriormente.
                Log($"Resolving game metadata for AppID {request.AppId}.");
                var detectionResult = _gameDetectionService.GetInstalledGames(steamPath);
                result.Logs.AddRange(detectionResult.Logs);

                if (!detectionResult.Success)
                {
                    result.Message = "No se pudieron enumerar los juegos instalados, así que el inicio sin conexión no puede continuar.";
                    return result;
                }

                detectedGame = detectionResult.Games
                    .FirstOrDefault(game => string.Equals(game.AppId, request.AppId, StringComparison.Ordinal));

                if (detectedGame == null)
                {
                    result.Message = $"No se encontró ningún juego instalado para el AppID {request.AppId}.";
                    Log(result.Message);
                    return result;
                }

                result.GameName = detectedGame.Name;
            }

            var targetAccount = ResolveTargetAccount(steamPath, request, detectedGame, result, Log);
            if (targetAccount == null)
            {
                return result;
            }

            Log($"Launching {result.GameName} with account {targetAccount.SteamId} in {(request.Offline ? "offline" : "online")} mode.");
            var launchResult = await _offlineLaunchService.SwitchAccountAndLaunchAsync(
                steamPath,
                targetAccount,
                request.AppId,
                result.GameName,
                request.Offline,
                request.PersonaState,
                cancellationToken);

            result.Success = launchResult.Success;
            result.Cancelled = launchResult.Cancelled;
            result.Message = launchResult.Message;
            result.Logs.AddRange(launchResult.Logs);

            if (result.Success && !string.IsNullOrWhiteSpace(request.AppId) && detectedGame != null)
            {
                var settings = _settingsService.Load();

                _ = MonitorGameSessionAsync(
                        steamPath,
                        targetAccount.SteamId,
                        request.AppId,
                        result.GameName,
                        detectedGame.InstallDir)
                    .ContinueWith(
                        task => _logger.Log("game-session-monitor", $"Monitor failed: {task.Exception}"),
                        TaskContinuationOptions.OnlyOnFaulted);
            }

            return result;
        }

        private SteamAccountModel? ResolveTargetAccount(
            string steamPath,
            LaunchRequest request,
            GameModel? detectedGame,
            LaunchExecutionResult result,
            Action<string> log)
        {
            if (!string.IsNullOrWhiteSpace(request.PreferredSteamId))
            {
                var preferredAccount = _steamAccountService.GetAccountBySteamId(steamPath, request.PreferredSteamId);
                if (preferredAccount == null)
                {
                    result.Message = "La cuenta de Steam seleccionada ya no está disponible localmente.";
                    log(result.Message);
                    return null;
                }

                result.GameName = string.IsNullOrWhiteSpace(result.GameName) ? request.AppId : result.GameName;
                return preferredAccount;
            }

            if (!request.UseAssociatedAccount)
            {
                result.Message = "Esta solicitud de inicio necesita una cuenta asociada para continuar de forma segura.";
                log(result.Message);
                return null;
            }

            if (detectedGame == null || string.IsNullOrWhiteSpace(detectedGame.AssociatedSteamId))
            {
                result.RequiresAccountSelection = true;
                result.Message = $"No se encontró una cuenta asociada para {result.GameName}. Selecciona una cuenta para continuar.";
                log(result.Message);
                return null;
            }

            var associatedAccount = _steamAccountService.GetAccountBySteamId(steamPath, detectedGame.AssociatedSteamId);
            if (associatedAccount == null)
            {
                result.Message = $"La cuenta asociada a {result.GameName} no está disponible localmente, así que el launcher no continuará silenciosamente con otra cuenta.";
                log(result.Message);
                return null;
            }

            return associatedAccount;
        }

        private async Task MonitorGameSessionAsync(
            string steamPath,
            string steamId,
            string appId,
            string gameName,
            string installDir)
        {
            try
            {
                // Esperar a que Steam lance el juego
                await Task.Delay(TimeSpan.FromSeconds(15));

                if (string.IsNullOrWhiteSpace(installDir))
                {
                    return;
                }

                bool wasRunning = false;
                int checksWithoutProcess = 0;

                while (true)
                {
                    bool isRunning = IsGameProcessRunning(installDir);

                    if (isRunning)
                    {
                        wasRunning = true;
                        checksWithoutProcess = 0;
                    }
                    else if (wasRunning)
                    {
                        checksWithoutProcess++;
                        if (checksWithoutProcess >= 3)
                        {
                            break; // El juego cerró
                        }
                    }
                    else
                    {
                        checksWithoutProcess++;
                        if (checksWithoutProcess >= 12)
                        {
                            return; // No se detectó nunca (60s)
                        }
                    }

                    await Task.Delay(TimeSpan.FromSeconds(5));
                }

                // Juego finalizado, hacer backup del userdata
                _userDataService.BackupGameData(steamPath, steamId, appId, gameName);
                _gameSaveBackupService.BackupGameSave(appId, gameName, steamPath, steamId);
            }
            catch (Exception ex)
            {
                _logger.Log("game-session-monitor", $"Watcher stopped with error: {ex.Message}");
            }
        }

        private static bool IsGameProcessRunning(string installDir)
        {
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (!p.HasExited && p.MainModule?.FileName != null)
                        {
                            if (p.MainModule.FileName.Contains(installDir, StringComparison.OrdinalIgnoreCase))
                            {
                                return true;
                            }
                        }
                    }
                    catch
                    {
                        // Ignorar procesos del sistema
                    }
                }
            }
            catch (Exception ex)
            {
                // El escaneo de procesos puede fallar por permisos; se registra sin tumbar el launcher.
                Debug.WriteLine(ex.Message);
            }
            return false;
        }
    }
}
