using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Handlers;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Mantiene una sola fuente de verdad para lanzamientos, activacion Denuvo y reanudacion por cuenta.
    /// </summary>
    public sealed class GameLaunchFlowService : IGameLaunchFlowService
    {
        private readonly IMainWindowContext _context;
        private readonly IGameLaunchCoordinatorService _gameLaunchCoordinator;
        private readonly IGameAccountResolverService _gameAccountResolver;
        private readonly ISteamAccountService _steamAccountService;
        private readonly IOfflineLaunchService _offlineLaunchService;
        private readonly ISteamGameDetectionService _gameDetectionService;
        private readonly IInstallFolderArtworkResolver _installFolderArtworkResolver;
        private readonly GameUserDataService _gameUserDataService;

        private LaunchRequest? _pendingAssociationLaunchRequest;

        public GameLaunchFlowService(
            IMainWindowContext context,
            IGameLaunchCoordinatorService gameLaunchCoordinator,
            IGameAccountResolverService gameAccountResolver,
            ISteamAccountService steamAccountService,
            IOfflineLaunchService offlineLaunchService,
            ISteamGameDetectionService gameDetectionService,
            IInstallFolderArtworkResolver installFolderArtworkResolver,
            GameUserDataService gameUserDataService)
        {
            _context = context;
            _gameLaunchCoordinator = gameLaunchCoordinator;
            _gameAccountResolver = gameAccountResolver;
            _steamAccountService = steamAccountService;
            _offlineLaunchService = offlineLaunchService;
            _gameDetectionService = gameDetectionService;
            _installFolderArtworkResolver = installFolderArtworkResolver;
            _gameUserDataService = gameUserDataService;
        }

        public async Task LaunchGameAsync(LaunchRequest request)
        {
            var workflowCancellation = await _context.AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operacion de Steam en curso. Espera a que termine antes de iniciar otro juego.");
            if (workflowCancellation == null)
            {
                _context.ShowToast("Ya hay una operacion de Steam en curso. Espera a que termine antes de iniciar otro juego.");
                return;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(_context.SteamPath))
                {
                    _context.ShowLaunchFailure("No se pudo localizar Steam en este equipo.");
                    return;
                }

                var result = await _gameLaunchCoordinator.LaunchGameAsync(_context.SteamPath, request, workflowCancellation.Token);
                _context.PersistLogs("game-launch", result.Logs);

                if (result.Cancelled)
                {
                    return;
                }

                if (result.RequiresAccountSelection)
                {
                    _pendingAssociationLaunchRequest = CloneLaunchRequest(request);
                    PromptAccountSelection(result.AppId, result.Message);
                    return;
                }

                if (!result.Success)
                {
                    _pendingAssociationLaunchRequest = null;
                    _context.ShowLaunchFailure(result.Message);
                    return;
                }

                _pendingAssociationLaunchRequest = null;
                _context.ShowToast(result.Message);
                _context.SendAccountsToWeb();
            }
            finally
            {
                _context.ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        public async Task ActivateDenuvoGameAsync(LaunchRequest request)
        {
            var workflowCancellation = await _context.AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operacion de Steam en curso. Espera a que termine antes de iniciar otro juego por primera vez.");
            if (workflowCancellation == null)
            {
                _context.ShowToast("Ya hay una operacion de Steam en curso. Espera a que termine antes de iniciar otro juego por primera vez.");
                return;
            }

            var logs = new List<string>();
            void Log(string message) => logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (string.IsNullOrWhiteSpace(_context.SteamPath))
                {
                    _context.ShowLaunchFailure("No se pudo localizar Steam en este equipo.");
                    return;
                }

                var detectedGame = FindInstalledGame(_context.SteamPath, request.AppId, logs);
                if (detectedGame == null)
                {
                    _context.ShowLaunchFailure($"No se encontro ningun juego instalado para el AppID {request.AppId}.");
                    return;
                }

                var installPath = BuildInstallPath(detectedGame);
                if (string.IsNullOrWhiteSpace(installPath) || !Directory.Exists(installPath))
                {
                    _context.ShowLaunchFailure($"No se pudo ubicar la carpeta de instalacion de {detectedGame.Name}.");
                    return;
                }

                var baselineProcesses = GetGameProcessSnapshots(installPath);
                if (baselineProcesses.Count > 0)
                {
                    _context.ShowLaunchFailure("Cierra el juego antes de usar Iniciar por primera vez.");
                    return;
                }

                var baselineProcessIds = baselineProcesses
                    .Select(process => process.Id)
                    .ToHashSet();

                var activationRequest = CloneLaunchRequest(request);
                activationRequest.GameName = string.IsNullOrWhiteSpace(request.GameName)
                    ? detectedGame.Name
                    : request.GameName;
                activationRequest.Offline = false;
                activationRequest.PersonaState = 1;
                activationRequest.ActivateDenuvo = true;

                Log($"Starting DENUVO activation for {activationRequest.GameName} ({activationRequest.AppId}).");
                var launchResult = await _gameLaunchCoordinator.LaunchGameAsync(
                    _context.SteamPath,
                    activationRequest,
                    workflowCancellation.Token);
                logs.AddRange(launchResult.Logs);

                if (launchResult.Cancelled)
                {
                    Log("DENUVO activation was cancelled before the game finished opening.");
                    return;
                }

                if (launchResult.RequiresAccountSelection)
                {
                    _pendingAssociationLaunchRequest = CloneLaunchRequest(activationRequest);
                    PromptAccountSelection(launchResult.AppId, launchResult.Message);
                    return;
                }

                if (!launchResult.Success)
                {
                    _pendingAssociationLaunchRequest = null;
                    _context.ShowLaunchFailure(launchResult.Message);
                    return;
                }

                _pendingAssociationLaunchRequest = null;

                var preferredExecutableNames = GetPreferredExecutableNames(installPath, detectedGame.Name);
                _context.ShowToast($"{launchResult.GameName} iniciado en linea. Esperando a que se abra...");

                var startedProcesses = await WaitForActivatedGameProcessesAsync(
                    installPath,
                    baselineProcessIds,
                    preferredExecutableNames,
                    workflowCancellation.Token,
                    Log);

                if (startedProcesses.Count == 0)
                {
                    _context.ShowLaunchFailure(
                        "El juego se inicio, pero no se detecto un proceso nuevo en su carpeta de instalacion. " +
                        "Cierralo manualmente y vuelve a intentarlo.");
                    return;
                }

                var baselineTickets = GetTicketFilesSnapshot(installPath);
                var maxDelaySeconds = _context.LauncherSettings.DenuvoActivationDelaySeconds;
                if (maxDelaySeconds <= 0) maxDelaySeconds = 10;

                _context.ShowToast($"Juego detectado. Monitoreando ticket Denuvo (máx {maxDelaySeconds} segundos)...");
                Log($"Denuvo activation dynamic monitoring started. Max delay: {maxDelaySeconds}s.");
                
                var loopIntervalMs = 500;
                var totalWaitedMs = 0;
                var ticketChanged = false;

                while (totalWaitedMs < maxDelaySeconds * 1000)
                {
                    workflowCancellation.Token.ThrowIfCancellationRequested();

                    var currentTickets = GetTicketFilesSnapshot(installPath);
                    if (!currentTickets.SetEquals(baselineTickets))
                    {
                        Log("Dynamic monitoring: Denuvo ticket file change detected!");
                        ticketChanged = true;
                        break;
                    }

                    await Task.Delay(loopIntervalMs, workflowCancellation.Token);
                    totalWaitedMs += loopIntervalMs;
                }

                if (!ticketChanged)
                {
                    Log("Dynamic monitoring: Max delay reached without detecting ticket changes. Proceeding to close.");
                }

                if (!await CloseActivatedGameProcessesAsync(
                        installPath,
                        baselineProcessIds,
                        workflowCancellation.Token,
                        Log))
                {
                    _context.ShowLaunchFailure(
                        "El juego se abrio, pero no se pudo cerrar automaticamente. " +
                        "Cierralo manualmente y vuelve a intentarlo.");
                    return;
                }

                var offlineAccount = _steamAccountService.GetAccountBySteamId(
                    _context.SteamPath,
                    activationRequest.PreferredSteamId);
                if (offlineAccount == null)
                {
                    _context.ShowLaunchFailure(
                        "El primer inicio se completo, pero no se pudo resolver la cuenta para devolver Steam a modo desconectado.");
                    return;
                }

                _context.ShowToast("Juego cerrado. Cambiando Steam a modo desconectado...");
                var offlineSwitchResult = await _offlineLaunchService.SwitchAccountAndLaunchAsync(
                    _context.SteamPath,
                    offlineAccount,
                    activationRequest.AppId,
                    detectedGame.Name,
                    offline: true,
                    personaState: 0,
                    workflowCancellation.Token);
                logs.AddRange(offlineSwitchResult.Logs);

                if (offlineSwitchResult.Cancelled)
                {
                    Log("Steam offline transition was cancelled after the DENUVO activation closed the game.");
                    return;
                }

                if (!offlineSwitchResult.Success)
                {
                    _context.ShowLaunchFailure(
                        $"El primer inicio se completo, pero Steam no pudo volver a modo desconectado. {offlineSwitchResult.Message}");
                    return;
                }

                const string activationCompleteMessage =
                    "Primer inicio completado. Steam cambio a modo desconectado y ya puede iniciar offline.";
                _context.ShowToast(activationCompleteMessage);
                _context.ShowLauncherFromTray();
                _context.ShowInformationMessage(activationCompleteMessage, "OffgamerPC Launcher");
                _context.SendAccountsToWeb();
            }
            catch (OperationCanceledException)
            {
                Log("DENUVO activation flow cancelled.");
            }
            catch (Exception ex)
            {
                Log($"DENUVO activation flow failed with exception: {ex.Message}");
                _context.ShowLaunchFailure($"Ocurrio un error inesperado al activar el juego: {ex.Message}");
            }
            finally
            {
                _context.PersistLogs("denuvo-activation", logs);
                _context.ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        public async Task AssignAccountAndResumeAsync(string appId, string steamId)
        {
            try
            {
                _gameAccountResolver.SaveManualAssociation(appId, steamId);
                _context.ShowToast("Cuenta asignada exitosamente.");
                await _context.SendGamesToWebAsync();

                if (_pendingAssociationLaunchRequest == null ||
                    !string.Equals(_pendingAssociationLaunchRequest.AppId, appId, StringComparison.Ordinal))
                {
                    return;
                }

                var resumedRequest = CloneLaunchRequest(_pendingAssociationLaunchRequest);
                resumedRequest.PreferredSteamId = steamId;
                resumedRequest.UseAssociatedAccount = true;

                var account = _steamAccountService.GetAccountBySteamId(_context.SteamPath ?? string.Empty, steamId);
                if (account != null)
                {
                    resumedRequest.PreferredAccountName = account.AccountName;
                }

                if (resumedRequest.ActivateDenuvo)
                {
                    await ActivateDenuvoGameAsync(resumedRequest);
                    return;
                }

                await LaunchGameAsync(resumedRequest);
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo asignar la cuenta: {ex.Message}");
            }
        }

        public async Task ClearAccountAsync(string appId)
        {
            try
            {
                _gameAccountResolver.ClearManualAssociation(appId);
                _context.ShowToast("Asignacion eliminada.");
                await _context.SendGamesToWebAsync();

                if (_pendingAssociationLaunchRequest != null &&
                    string.Equals(_pendingAssociationLaunchRequest.AppId, appId, StringComparison.Ordinal))
                {
                    var message = _pendingAssociationLaunchRequest.ActivateDenuvo
                        ? "Selecciona una cuenta para continuar con el inicio por primera vez."
                        : "Selecciona una cuenta para continuar con el inicio sin conexion.";
                    PromptAccountSelection(appId, message);
                }
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo eliminar la asignacion: {ex.Message}");
            }
        }

        public void ClearPendingForSteamId(string steamId)
        {
            if (_pendingAssociationLaunchRequest != null &&
                string.Equals(_pendingAssociationLaunchRequest.PreferredSteamId, steamId, StringComparison.Ordinal))
            {
                _pendingAssociationLaunchRequest = null;
            }
        }

        public Task BackupGameUserDataAsync(string appId, string steamId, string gameName)
        {
            return _context.ExecuteUserDataOperationAsync(
                "userdata-backup",
                () => _gameUserDataService.BackupGameData(_context.SteamPath ?? string.Empty, steamId, appId, gameName));
        }

        public Task RestoreGameUserDataAsync(string appId, string steamId, string gameName)
        {
            return _context.ExecuteUserDataOperationAsync(
                "userdata-restore",
                () => _gameUserDataService.RestoreGameData(_context.SteamPath ?? string.Empty, steamId, appId, gameName));
        }

        public Task CopyGameUserDataAsync(string appId, string sourceSteamId, string targetSteamId, string gameName)
        {
            return _context.ExecuteUserDataOperationAsync(
                "userdata-copy",
                () => _gameUserDataService.CopyGameData(_context.SteamPath ?? string.Empty, sourceSteamId, targetSteamId, appId, gameName));
        }

        private void PromptAccountSelection(string appId, string message)
        {
            _context.ShowToast(message);
            _context.PostMessageToWeb(new
            {
                type = "promptAccountSelection",
                appId,
                message
            });
        }

        private GameModel? FindInstalledGame(string steamPath, string appId, ICollection<string> logs)
        {
            if (string.IsNullOrWhiteSpace(appId))
            {
                return null;
            }

            var detectionResult = _gameDetectionService.GetInstalledGames(steamPath);
            foreach (var log in detectionResult.Logs)
            {
                logs.Add(log);
            }

            if (!detectionResult.Success)
            {
                return null;
            }

            return detectionResult.Games
                .FirstOrDefault(game => string.Equals(game.AppId, appId, StringComparison.Ordinal));
        }

        private static string BuildInstallPath(GameModel game)
        {
            if (string.IsNullOrWhiteSpace(game.LibraryPath) || string.IsNullOrWhiteSpace(game.InstallDir))
            {
                return string.Empty;
            }

            return Path.Combine(game.LibraryPath, "steamapps", "common", game.InstallDir);
        }

        private HashSet<string> GetPreferredExecutableNames(string installPath, string gameName)
        {
            var executableNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var scanResult = _installFolderArtworkResolver.Scan(installPath, gameName, _ => { });

            if (!string.IsNullOrWhiteSpace(scanResult.PrimaryExecutablePath))
            {
                executableNames.Add(Path.GetFileName(scanResult.PrimaryExecutablePath));
            }

            if (!string.IsNullOrWhiteSpace(scanResult.SecondaryExecutablePath))
            {
                executableNames.Add(Path.GetFileName(scanResult.SecondaryExecutablePath));
            }

            return executableNames;
        }

        private static async Task<IReadOnlyList<TrackedGameProcess>> WaitForActivatedGameProcessesAsync(
            string installPath,
            HashSet<int> baselineProcessIds,
            HashSet<string> preferredExecutableNames,
            CancellationToken cancellationToken,
            Action<string> log)
        {
            var timeoutAt = DateTime.UtcNow.AddSeconds(90);
            var fallbackAt = DateTime.UtcNow.AddSeconds(preferredExecutableNames.Count > 0 ? 20 : 0);
            var waitingForPreferredLogged = false;

            while (DateTime.UtcNow < timeoutAt)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var newProcesses = GetGameProcessSnapshots(installPath)
                    .Where(process => !baselineProcessIds.Contains(process.Id))
                    .ToList();

                if (newProcesses.Count > 0)
                {
                    var preferredProcesses = preferredExecutableNames.Count == 0
                        ? newProcesses
                        : newProcesses
                            .Where(process => preferredExecutableNames.Contains(process.ExecutableName))
                            .ToList();

                    if (preferredProcesses.Count > 0)
                    {
                        log($"Detected game process: {DescribeProcesses(preferredProcesses)}.");
                        return preferredProcesses;
                    }

                    if (DateTime.UtcNow >= fallbackAt)
                    {
                        log($"Detected fallback game process: {DescribeProcesses(newProcesses)}.");
                        return newProcesses;
                    }

                    if (!waitingForPreferredLogged)
                    {
                        waitingForPreferredLogged = true;
                        log($"Detected helper process while waiting for the main executable: {DescribeProcesses(newProcesses)}.");
                    }
                }

                await Task.Delay(1000, cancellationToken);
            }

            log("Timed out while waiting for the game process to appear.");
            return Array.Empty<TrackedGameProcess>();
        }

        private static async Task<bool> CloseActivatedGameProcessesAsync(
            string installPath,
            HashSet<int> baselineProcessIds,
            CancellationToken cancellationToken,
            Action<string> log)
        {
            var launchedProcesses = GetGameProcessSnapshots(installPath)
                .Where(process => !baselineProcessIds.Contains(process.Id))
                .ToList();

            if (launchedProcesses.Count == 0)
            {
                log("The launched game processes were already closed before the automatic shutdown step.");
                return true;
            }

            var requestedGracefulClose = false;
            foreach (var launchedProcess in launchedProcesses)
            {
                try
                {
                    using var process = Process.GetProcessById(launchedProcess.Id);
                    if (process.HasExited)
                    {
                        continue;
                    }

                    if (!process.CloseMainWindow())
                    {
                        continue;
                    }

                    requestedGracefulClose = true;
                    log($"Requested graceful close for {launchedProcess.ExecutableName} ({launchedProcess.Id}).");
                }
                catch (Exception ex)
                {
                    log($"Graceful close failed for {launchedProcess.ExecutableName} ({launchedProcess.Id}): {ex.Message}");
                }
            }

            if (requestedGracefulClose)
            {
                await Task.Delay(3000, cancellationToken);
            }

            var remainingProcesses = GetGameProcessSnapshots(installPath)
                .Where(process => !baselineProcessIds.Contains(process.Id))
                .ToList();

            foreach (var remainingProcess in remainingProcesses)
            {
                try
                {
                    using var process = Process.GetProcessById(remainingProcess.Id);
                    if (process.HasExited)
                    {
                        continue;
                    }

                    process.Kill(entireProcessTree: true);
                    log($"Forced close for {remainingProcess.ExecutableName} ({remainingProcess.Id}).");
                }
                catch (Exception ex)
                {
                    log($"Forced close failed for {remainingProcess.ExecutableName} ({remainingProcess.Id}): {ex.Message}");
                }
            }

            if (remainingProcesses.Count > 0)
            {
                await Task.Delay(1500, cancellationToken);
            }

            var stillRunning = GetGameProcessSnapshots(installPath)
                .Where(process => !baselineProcessIds.Contains(process.Id))
                .ToList();

            if (stillRunning.Count > 0)
            {
                log($"Processes still running after the forced close: {DescribeProcesses(stillRunning)}.");
                return false;
            }

            log("All launched game processes were closed successfully.");
            return true;
        }

        private static List<TrackedGameProcess> GetGameProcessSnapshots(string installPath)
        {
            var processes = new List<TrackedGameProcess>();
            if (string.IsNullOrWhiteSpace(installPath) || !Directory.Exists(installPath))
            {
                return processes;
            }

            var normalizedRoot = NormalizeDirectoryPath(installPath);
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    if (!TryGetProcessExecutablePath(process, out var executablePath) ||
                        !IsPathInsideDirectory(executablePath, normalizedRoot))
                    {
                        continue;
                    }

                    processes.Add(new TrackedGameProcess
                    {
                        Id = process.Id,
                        ExecutablePath = executablePath,
                        ExecutableName = Path.GetFileName(executablePath)
                    });
                }
                finally
                {
                    process.Dispose();
                }
            }

            return processes;
        }

        private static bool TryGetProcessExecutablePath(Process process, out string executablePath)
        {
            executablePath = string.Empty;

            try
            {
                executablePath = process.MainModule?.FileName ?? string.Empty;
                if (string.IsNullOrWhiteSpace(executablePath))
                {
                    return false;
                }

                executablePath = Path.GetFullPath(executablePath);
                return !string.IsNullOrWhiteSpace(executablePath);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsPathInsideDirectory(string filePath, string normalizedRoot)
        {
            if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(normalizedRoot))
            {
                return false;
            }

            var normalizedFilePath = Path.GetFullPath(filePath);
            return normalizedFilePath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeDirectoryPath(string directoryPath)
        {
            var normalizedPath = Path.GetFullPath(directoryPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            return normalizedPath + Path.DirectorySeparatorChar;
        }

        private static string DescribeProcesses(IEnumerable<TrackedGameProcess> processes)
        {
            return string.Join(
                ", ",
                processes.Select(process => $"{process.ExecutableName} ({process.Id})"));
        }

        private static LaunchRequest CloneLaunchRequest(LaunchRequest request)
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

        private static HashSet<string> GetTicketFilesSnapshot(string installPath)
        {
            var snapshot = new HashSet<string>();
            try
            {
                var appDataDenuvo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Denuvo");
                AddFilesToSnapshot(appDataDenuvo, snapshot);
                AddFilesToSnapshot(installPath, snapshot);
                var licensesPath = Path.Combine(installPath, "licenses");
                AddFilesToSnapshot(licensesPath, snapshot);
            }
            catch
            {
                // Ignore folder access errors
            }
            return snapshot;
        }

        private static void AddFilesToSnapshot(string directory, HashSet<string> snapshot)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return;
            }

            try
            {
                var files = Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".ticket", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ||
                                f.Contains("licenses"));

                foreach (var file in files)
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        var key = $"{file}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
                        snapshot.Add(key);
                    }
                    catch
                    {
                        // Ignore file access errors
                    }
                }
            }
            catch
            {
                // Ignore directory access errors
            }
        }

        private sealed class TrackedGameProcess
        {
            public int Id { get; init; }
            public string ExecutablePath { get; init; } = string.Empty;
            public string ExecutableName { get; init; } = string.Empty;
        }
    }
}
