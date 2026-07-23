using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Implementa el workflow mas fragil del launcher: cerrar Steam, preparar archivos locales y volver a abrirlo en el estado requerido.
    /// </summary>
    /// <remarks>
    /// Este servicio manipula <c>loginusers.vdf</c>, valores del registro y partes especificas de <c>config.vdf</c> y <c>localconfig.vdf</c>
    /// para intentar que Steam reutilice una sesion local existente y cambie de cuenta sin intervencion manual.
    /// </remarks>
    public class OfflineLaunchService : IOfflineLaunchService
    {
        private const long SteamId64Offset = 76561197960265728;
        private static readonly string[] SteamUserProcessNames = { "steam", "steamwebhelper", "GameOverlayUI" };
        private const int SteamShutdownPollDelayMs = 500;
        private const int SteamShutdownPollCount = 10;
        private const int SteamStartupPollDelayMs = 500;
        private const int SteamStartupPollCount = 60;
        private const int SteamSessionReadyPollDelayMs = 500;
        private const int SteamOnlineSessionReadyPollCount = 60;
        private const int SteamOfflineSessionReadyPollCount = 180;
        private const int SteamLaunchAckPollDelayMs = 500;
        private const int SteamLaunchAckPollCount = 40;
        private const int SteamOnlineStartupSettleDelayMs = 1500;
        private const int SteamOfflineStartupSettleDelayMs = 3500;

        private readonly ISteamLoginUsersStore _loginUsersStore;
        private readonly ISteamVdfBackupService _vdfBackupService;

        /// <summary>
        /// Inicializa el servicio usando la implementacion predeterminada del store de usuarios de Steam.
        /// </summary>
        public OfflineLaunchService()
            : this(new SteamLoginUsersStore(), new SteamVdfBackupService())
        {
        }

        /// <summary>
        /// Inicializa el servicio con una implementacion especifica para leer y escribir <c>loginusers.vdf</c>.
        /// </summary>
        /// <param name="loginUsersStore">Store encargado del archivo de cuentas de Steam.</param>
        public OfflineLaunchService(ISteamLoginUsersStore loginUsersStore)
            : this(loginUsersStore, new SteamVdfBackupService())
        {
        }

        /// <summary>
        /// Inicializa el servicio con el store y el servicio de respaldos de VDF.
        /// </summary>
        /// <param name="loginUsersStore">Store encargado del archivo de cuentas.</param>
        /// <param name="vdfBackupService">Servicio de respaldo de VDF.</param>
        public OfflineLaunchService(ISteamLoginUsersStore loginUsersStore, ISteamVdfBackupService vdfBackupService)
        {
            _loginUsersStore = loginUsersStore;
            _vdfBackupService = vdfBackupService;
        }

        /// <summary>
        /// Fuerza la apertura manual del login de Steam limpiando el autologin y mostrando el selector de usuario.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="cancellationToken">Token para cancelar la operacion.</param>
        /// <returns>Resultado consolidado del workflow.</returns>
        public async Task<LaunchExecutionResult> OpenManualLoginAsync(string steamPath, CancellationToken cancellationToken = default)
        {
            var result = new LaunchExecutionResult();
            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            void LogStage(string stage, string message) => Log($"[{stage}] {message}");

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(steamPath))
                {
                    result.Message = "No se pudo localizar la carpeta de Steam.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                var exePath = Path.Combine(steamPath, "steam.exe");
                if (!File.Exists(exePath))
                {
                    result.Message = "No se encontro steam.exe en la carpeta configurada de Steam.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                if (!await ShutdownSteamAsync(exePath, message => LogStage("shutdown", message), cancellationToken))
                {
                    result.Message = "No se pudo cerrar Steam correctamente antes de abrir el acceso manual.";
                    return result;
                }

                DeleteRegistryValue(@"Software\Valve\Steam", "AutoLoginUser", message => LogStage("registry", message));
                DeleteRegistryValue(@"Software\Valve\Steam", "RememberPassword", message => LogStage("registry", message));

                if (HasAnyLoginUsersDocument(steamPath))
                {
                    if (!_loginUsersStore.TryPrepareForManualLogin(steamPath, message => LogStage("loginusers", message)))
                    {
                        result.Message = "No se pudo preparar Steam para mostrar el inicio de sesion manual.";
                        return result;
                    }
                }
                else
                {
                    LogStage("loginusers", "loginusers.vdf was not found. Continuing without local account neutralization.");
                }

                // config.vdf se ajusta para obligar a Steam a abrir el selector de cuentas aunque exista
                // una sesion local reutilizable.
                if (!UpdateConfigVdfUserChooser(_vdfBackupService, steamPath, alwaysShowUserChooser: true, message => LogStage("profile", message)))
                {
                    result.Message = "No se pudo preparar Steam para mostrar el selector de inicio de sesion.";
                    return result;
                }

                if (!StartSteam(exePath, "-userchooser", message => LogStage("steam-startup", message)))
                {
                    result.Message = "No se pudo abrir Steam para iniciar sesion manualmente.";
                    return result;
                }

                if (!await WaitForSteamStartupAsync(offline: false, message => LogStage("steam-startup", message), cancellationToken))
                {
                    result.Message = "Steam no termino de abrirse a tiempo para iniciar sesion manualmente.";
                    return result;
                }

                if (!OpenSteamLoginView(message => LogStage("steam-startup", message)))
                {
                    result.Message = "Steam se abrio, pero no se pudo forzar la pantalla de inicio de sesion.";
                    return result;
                }

                await TryFocusSteamLoginWindowAsync(message => LogStage("steam-startup", message), cancellationToken);

                result.Success = true;
                result.Message = "Steam se abrio en la pantalla de inicio de sesion. Ahora puedes agregar otra cuenta.";
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
                result.Message = string.Empty;
                LogStage("cancel", "The manual Steam login workflow was cancelled because a newer request took priority.");
                return result;
            }
        }

        /// <summary>
        /// Prepara una cuenta concreta y opcionalmente lanza un juego usando el estado online u offline solicitado.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="account">Cuenta objetivo.</param>
        /// <param name="appId">AppId del juego o cadena vacia para solo cambiar cuenta.</param>
        /// <param name="gameName">Nombre del juego para mensajes.</param>
        /// <param name="offline"><see langword="true"/> para forzar modo sin conexion.</param>
        /// <param name="personaState">Persona state deseado cuando el flujo es online.</param>
        /// <param name="cancellationToken">Token para cancelar la operacion.</param>
        /// <returns>Resultado consolidado del workflow.</returns>
        public Task<LaunchExecutionResult> SwitchAccountAndLaunchAsync(string steamPath, SteamAccountModel account, string appId, string gameName, bool offline, int personaState = -1, CancellationToken cancellationToken = default)
        {
            return ExecuteSteamWorkflowAsync(steamPath, account, appId, gameName, offline, repairRequested: false, personaState, RepairLevel.Basic, cancellationToken);
        }

        /// <summary>
        /// Ejecuta una reparacion previa del estado local de Steam para una cuenta y termina dejando Steam abierto en offline.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="account">Cuenta objetivo.</param>
        /// <param name="repairLevel">Profundidad de la limpieza previa.</param>
        /// <param name="cancellationToken">Token para cancelar la operacion.</param>
        /// <returns>Resultado consolidado del workflow.</returns>
        public Task<LaunchExecutionResult> RepairOfflineAccountStateAsync(string steamPath, SteamAccountModel account, RepairLevel repairLevel, CancellationToken cancellationToken = default)
        {
            return ExecuteSteamWorkflowAsync(
                steamPath,
                account,
                string.Empty,
                account.Name,
                offline: true,
                repairRequested: true,
                personaState: 0,
                repairLevel,
                cancellationToken);
        }

        private async Task<LaunchExecutionResult> ExecuteSteamWorkflowAsync(
            string steamPath,
            SteamAccountModel account,
            string appId,
            string gameName,
            bool offline,
            bool repairRequested,
            int personaState,
            RepairLevel repairLevel,
            CancellationToken cancellationToken)
        {
            var result = new LaunchExecutionResult
            {
                AppId = appId,
                GameName = gameName
            };

            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            void LogStage(string stage, string message) => Log($"[{stage}] {message}");

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(steamPath) || string.IsNullOrWhiteSpace(account.SteamId))
                {
                    result.Message = "Faltan la ruta de Steam o los datos de la cuenta en la solicitud de inicio.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                var effectivePersonaState = ResolvePersonaState(offline, personaState);
                offline = offline || effectivePersonaState == 0;

                var exePath = Path.Combine(steamPath, "steam.exe");
                if (!File.Exists(exePath))
                {
                    result.Message = "No se encontró steam.exe en la carpeta configurada de Steam.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                if (!HasAnyLoginUsersDocument(steamPath))
                {
                    result.Message = "No se encontró loginusers.vdf ni su respaldo, así que el launcher no puede cambiar de cuenta de forma segura.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                var loginLogPath = Path.Combine(steamPath, "logs", "steamui_login.txt");
                var consoleLogPath = Path.Combine(steamPath, "logs", "console_log.txt");

                // Antes de tocar archivos se inspecciona si loginusers y el registro ya describen la cuenta/modo esperados.
                var preparationState = InspectCurrentPreparation(steamPath, account.SteamId, offline, message => LogStage("precheck", message));
                if (!preparationState.TargetAccountFound)
                {
                    LogStage("repair", "The requested account was not found in the primary loginusers view. Trying backup recovery before failing.");
                    if (_loginUsersStore.TryRepairPrimaryFromBackup(steamPath, message => LogStage("repair", message)))
                    {
                        preparationState = InspectCurrentPreparation(steamPath, account.SteamId, offline, message => LogStage("precheck", message));
                    }
                }

                if (!preparationState.TargetAccountFound)
                {
                    result.Message = repairRequested
                        ? "No se pudo reparar el estado local porque la cuenta ya no aparece en loginusers.vdf ni en su respaldo."
                        : "La cuenta de Steam seleccionada ya no aparece registrada en loginusers.vdf.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                var targetAccountName = string.IsNullOrEmpty(preparationState.TargetAccountName)
                    ? account.AccountName
                    : preparationState.TargetAccountName;

                if (string.IsNullOrEmpty(targetAccountName))
                {
                    result.Message = "La cuenta de Steam seleccionada no expone un AccountName en loginusers.vdf.";
                    LogStage("precheck", result.Message);
                    return result;
                }

                if (!offline && !preparationState.AllowAutoLoginEnabled)
                {
                    LogStage("precheck", "The selected account is currently marked with AllowAutoLogin=0. Continuing anyway because the switch flow refreshes loginusers.vdf before Steam starts.");
                    result.Message = string.Empty;
                }

                LogStage("precheck", $"Preparing {(repairRequested ? "repair" : "launch")} for account {account.SteamId} ({FormatValueForLog(targetAccountName)}).");

                if (!await ShutdownSteamAsync(exePath, message => LogStage("shutdown", message), cancellationToken))
                {
                    result.Message = "No se pudo cerrar Steam correctamente antes de cambiar de cuenta.";
                    return result;
                }

                // loginusers.vdf es el punto mas delicado: aqui se marcan MostRecent, RememberPassword,
                // WantsOfflineMode, SkipOfflineModeWarning y AllowAutoLogin para sesgar el siguiente arranque.
                LogStage("switch", "Refreshing loginusers.vdf using the unified Steam switch flow.");
                if (!TryPrepareLoginUsers(steamPath, account.SteamId, offline, message => LogStage("switch", message), out var preparedUser))
                {
                    result.Message = repairRequested
                        ? "El launcher no pudo reparar loginusers.vdf para la cuenta seleccionada."
                        : "El launcher no pudo preparar la sesión de Steam para la cuenta seleccionada.";
                    return result;
                }

                targetAccountName = string.IsNullOrEmpty(preparedUser?.AccountName)
                    ? targetAccountName
                    : preparedUser!.AccountName;

                LogStage("registry", "Refreshing Steam registry values using the unified switch flow.");
                if (!UpdateRegistry(targetAccountName, message => LogStage("registry", message)))
                {
                    result.Message = "El launcher no pudo guardar la cuenta objetivo de Steam en el registro.";
                    return result;
                }

                if (repairRequested &&
                    !ApplyRepairLevel(_vdfBackupService, steamPath, account, repairLevel, message => LogStage("repair", message)))
                {
                    result.Message = "El launcher no pudo completar la limpieza preparatoria del nivel de reparación seleccionado.";
                    return result;
                }

                // localconfig.vdf no se parsea completo: solo se reescribe el valor numerico de ePersonaState
                // para pedir a Steam un arranque offline (0) o un estado online concreto.
                if (!UpdateLocalConfigPersonaState(steamPath, account.SteamId, effectivePersonaState, message => LogStage("profile", message)))
                {
                    result.Message = "El launcher no pudo preparar el perfil local de Steam para la cuenta seleccionada.";
                    return result;
                }

                // config.vdf se devuelve a AlwaysShowUserChooser=0 para que futuros arranques vuelvan
                // al flujo normal de autologin en lugar de mostrar siempre el selector.
                UpdateConfigVdfUserChooser(_vdfBackupService, steamPath, alwaysShowUserChooser: false, message => LogStage("profile", message));

                var loginLogCursor = GetLogLength(loginLogPath);
                if (!StartSteam(exePath, string.Empty, message => LogStage("steam-startup", message)))
                {
                    result.Message = "No se pudo abrir Steam después de preparar la cuenta seleccionada.";
                    return result;
                }

                if (!await WaitForSteamStartupAsync(offline, message => LogStage("steam-startup", message), cancellationToken))
                {
                    result.Message = "Steam no terminó de iniciar a tiempo, así que se canceló el inicio.";
                    return result;
                }

                var sessionStatus = await WaitForSteamSessionReadyAsync(
                    loginLogPath,
                    loginLogCursor,
                    offline,
                    message => LogStage("steam-session", message),
                    cancellationToken);

                if (!offline &&
                    !sessionStatus.Success &&
                    HasTrailingWhitespace(targetAccountName) &&
                    RequiresManualCredentials(sessionStatus))
                {
                    LogStage("steam-session", "Steam requested credentials while using the exact AccountName. Retrying once with a trimmed AutoLoginUser fallback.");
                    sessionStatus = await RetrySteamStartupWithTrimmedAccountNameAsync(
                        exePath,
                        loginLogPath,
                        targetAccountName,
                        offline,
                        message => LogStage("steam-session", message),
                        cancellationToken);
                }

                var allowOfflineGameLaunchFallback =
                    offline &&
                    !sessionStatus.Success &&
                    !string.IsNullOrWhiteSpace(appId) &&
                    GetRunningSteamProcesses().Length > 0;

                if (allowOfflineGameLaunchFallback)
                {
                    // Algunos clientes de Steam no dejan una confirmacion limpia en steamui_login.txt aun cuando
                    // la sesion offline ya quedo utilizable. Si Steam sigue vivo, se intenta lanzar el juego igual.
                    LogStage("game-launch", "Steam did not provide a clean offline confirmation, but it is still running. Continuing with a TcNo-style direct game launch attempt.");
                }

                if (!sessionStatus.Success && !allowOfflineGameLaunchFallback)
                {
                    var failureMessage = offline
                        ? BuildOfflineFailureMessage(preparationState, sessionStatus)
                        : BuildOnlineFailureMessage(preparationState, sessionStatus);

                    result.Message = repairRequested
                        ? $"No se pudo reparar el estado local de la cuenta. {failureMessage}"
                        : failureMessage;
                    return result;
                }

                if (!string.IsNullOrWhiteSpace(appId) &&
                    !await LaunchGameAsync(exePath, consoleLogPath, appId, message => LogStage("game-launch", message), cancellationToken))
                {
                    result.Message = $"Steam se abrió para {GetAccountLabel(account)}, pero no se pudo iniciar el juego.";
                    return result;
                }

                result.Success = true;
                result.Message = repairRequested
                    ? $"Se reparó el estado local y Steam se abrió para {GetAccountLabel(account)} en modo sin conexión."
                    : BuildSuccessMessage(gameName, account, offline, string.IsNullOrWhiteSpace(appId));
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
                result.Message = string.Empty;
                LogStage("cancel", "The Steam workflow was cancelled because a newer request took priority.");
                return result;
            }
        }

        private bool TryPrepareLoginUsers(string steamPath, string steamId, bool offline, Action<string> log, out SteamLoginUserEntry? preparedUser)
        {
            if (_loginUsersStore.TryPrepareUserForSwitch(steamPath, steamId, offline, log, out preparedUser))
            {
                return true;
            }

            log("The primary loginusers document could not be prepared directly. Trying to restore loginusers.vdf from loginusers.vdf_last and retry once.");
            if (!_loginUsersStore.TryRepairPrimaryFromBackup(steamPath, log))
            {
                return false;
            }

            return _loginUsersStore.TryPrepareUserForSwitch(steamPath, steamId, offline, log, out preparedUser);
        }

        private PreparationState InspectCurrentPreparation(string steamPath, string targetSteamId, bool offline, Action<string> log)
        {
            var state = new PreparationState();
            var targetUser = _loginUsersStore.GetUser(steamPath, targetSteamId, log);

            if (targetUser != null)
            {
                state.TargetAccountFound = true;
                state.TargetAccountName = targetUser.AccountName;
                state.AllowAutoLoginEnabled = targetUser.AllowAutoLogin;
                state.SelectionAlreadyPrepared =
                    targetUser.MostRecent &&
                    targetUser.RememberPassword &&
                    targetUser.WantsOfflineMode == offline &&
                    targetUser.SkipOfflineModeWarning == offline;

                if (state.SelectionAlreadyPrepared)
                {
                    log("loginusers.vdf inspection: target account already has the requested mode prepared.");
                }
                else
                {
                    log("loginusers.vdf inspection: target account needs MostRecent/offline flags to be refreshed.");
                }

                log($"loginusers.vdf inspection: AllowAutoLogin={(state.AllowAutoLoginEnabled ? "1" : "0")} for the requested account.");
            }
            else
            {
                log("loginusers.vdf inspection: the requested account could not be loaded from loginusers.vdf or loginusers.vdf_last.");
            }

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                var autoLoginUser = key?.GetValue("AutoLoginUser")?.ToString() ?? string.Empty;
                state.RegistryAlreadyPrepared = state.TargetAccountFound &&
                    string.Equals(autoLoginUser, state.TargetAccountName, StringComparison.Ordinal);

                if (state.RegistryAlreadyPrepared)
                {
                    log("Registry inspection: AutoLoginUser already matches the requested account exactly.");
                }
                else
                {
                    log($"Registry inspection: current AutoLoginUser is {FormatValueForLog(autoLoginUser)}.");
                }
            }
            catch (Exception ex)
            {
                log($"Registry inspection failed: {ex.Message}");
            }

            return state;
        }

        private static int ResolvePersonaState(bool offline, int personaState)
        {
            if (personaState >= 0 && personaState <= 7)
            {
                return personaState;
            }

            return offline ? 0 : 1;
        }

        private static bool ApplyRepairLevel(ISteamVdfBackupService vdfBackupService, string steamPath, SteamAccountModel account, RepairLevel repairLevel, Action<string> log)
        {
            try
            {
                log($"Running {GetRepairLevelLabel(repairLevel)} repair tasks.");
                ApplyBasicRepair(steamPath, log);

                if (repairLevel >= RepairLevel.Intermediate)
                {
                    ApplyIntermediateRepair(steamPath, log);
                }

                if (repairLevel >= RepairLevel.Deep)
                {
                    ApplyDeepRepair(vdfBackupService, steamPath, account, log);
                }

                return true;
            }
            catch (Exception ex)
            {
                log($"Repair level execution failed: {ex.Message}");
                return false;
            }
        }

        private static void ApplyBasicRepair(string steamPath, Action<string> log)
        {
            ClearDirectoryContents(Path.Combine(steamPath, "logs"), recursive: true, "Steam logs", log);
            ClearDirectoryContents(Path.Combine(steamPath, "dumps"), recursive: true, "Steam dumps", log);
            ClearFilesByPattern(steamPath, "*.log", SearchOption.TopDirectoryOnly, "Steam UI logs", log);
            ClearFilesByPattern(steamPath, "*.last", SearchOption.TopDirectoryOnly, "Steam UI last-files", log);
            ClearDirectoryContents(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Steam", "htmlcache"),
                recursive: true,
                "Steam HTML cache",
                log);
        }

        private static void ApplyIntermediateRepair(string steamPath, Action<string> log)
        {
            ClearFilesByPattern(Path.Combine(steamPath, "appcache"), "*.*", SearchOption.TopDirectoryOnly, "Steam appcache", log);
            ClearFilesByPattern(Path.Combine(steamPath, "appcache", "httpcache"), "*.*", SearchOption.AllDirectories, "Steam httpcache", log);
            ClearFilesByPattern(Path.Combine(steamPath, "depotcache"), "*.*", SearchOption.TopDirectoryOnly, "Steam depotcache", log);
            ClearDirectoryContents(LauncherPaths.ArtworkCacheRoot, recursive: true, "launcher artwork cache", log);
            RequestWebViewCacheReset(log);
        }

        private static void ApplyDeepRepair(ISteamVdfBackupService vdfBackupService, string steamPath, SteamAccountModel account, Action<string> log)
        {
            var backupRoot = Path.Combine(
                LauncherPaths.RepairRoot,
                $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{SanitizePathSegment(account.SteamId)}");

            Directory.CreateDirectory(backupRoot);
            // El nivel profundo respalda primero los artefactos que mas influyen en sesion/autologin
            // para poder reconstruir el estado manualmente si Steam queda peor despues de la limpieza.
            // Realizar copia de seguridad automática preventora
            vdfBackupService.CreateBackup(steamPath, log);

            BackupFileIfPresent(Path.Combine(steamPath, "config", "config.vdf"), backupRoot, log);
            BackupFileIfPresent(Path.Combine(steamPath, "config", "loginusers.vdf"), backupRoot, log);
            BackupFileIfPresent(Path.Combine(steamPath, "config", "loginusers.vdf_last"), backupRoot, log);
            BackupFilesByPattern(steamPath, "ssfn*", backupRoot, log);

            DeleteFileIfPresent(Path.Combine(steamPath, "config", "config.vdf"), "Steam config.vdf", log);

            var loginUsersBackupPath = Path.Combine(steamPath, "config", "loginusers.vdf_last");
            var loginUsersPrimaryPath = Path.Combine(steamPath, "config", "loginusers.vdf");
            if (File.Exists(loginUsersBackupPath))
            {
                File.Copy(loginUsersBackupPath, loginUsersPrimaryPath, overwrite: true);
                log("loginusers.vdf was refreshed from loginusers.vdf_last during deep repair.");
            }

            DeleteFilesByPattern(steamPath, "ssfn*", SearchOption.TopDirectoryOnly, "Steam ssfn files", log);
            DeleteRegistryValue(@"Software\Valve\Steam", "AutoLoginUser", log);
            DeleteRegistryValue(@"Software\Valve\Steam", "LastGameNameUsed", log);
            DeleteRegistryValue(@"Software\Valve\Steam", "PseudoUUID", log);
            DeleteRegistryValue(@"Software\Valve\Steam", "RememberPassword", log);
        }

        private static void RequestWebViewCacheReset(Action<string> log)
        {
            try
            {
                Directory.CreateDirectory(LauncherPaths.DiagnosticsRoot);
                File.WriteAllText(LauncherPaths.WebViewResetFlagPath, DateTime.Now.ToString("O"), Encoding.UTF8);
                log("The launcher WebView cache was marked to be cleared on the next startup.");
            }
            catch (Exception ex)
            {
                log($"Could not mark the WebView cache for reset: {ex.Message}");
            }
        }

        private static void ClearDirectoryContents(string path, bool recursive, string label, Action<string> log)
        {
            if (!Directory.Exists(path))
            {
                log($"{label} was not present. Nothing to clear.");
                return;
            }

            var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            foreach (var file in Directory.GetFiles(path, "*.*", option))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    log($"Could not delete {file}: {ex.Message}");
                }
            }

            log($"{label} cleared.");
        }

        private static void ClearFilesByPattern(string path, string pattern, SearchOption searchOption, string label, Action<string> log)
        {
            DeleteFilesByPattern(path, pattern, searchOption, label, log);
        }

        private static void DeleteFilesByPattern(string path, string pattern, SearchOption searchOption, string label, Action<string> log)
        {
            if (!Directory.Exists(path))
            {
                log($"{label} was not present. Nothing to delete.");
                return;
            }

            foreach (var file in Directory.GetFiles(path, pattern, searchOption))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    log($"Could not delete {file}: {ex.Message}");
                }
            }

            log($"{label} cleared.");
        }

        private static void DeleteFileIfPresent(string path, string label, Action<string> log)
        {
            try
            {
                if (!File.Exists(path))
                {
                    log($"{label} was not present. Nothing to delete.");
                    return;
                }

                File.Delete(path);
                log($"{label} deleted.");
            }
            catch (Exception ex)
            {
                log($"Could not delete {label}: {ex.Message}");
            }
        }

        private static void DeleteRegistryValue(string keyPath, string valueName, Action<string> log)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
                if (key?.GetValue(valueName) == null)
                {
                    log($"Registry value {valueName} was not present. Nothing to clear.");
                    return;
                }

                key.DeleteValue(valueName, throwOnMissingValue: false);
                log($"Registry value {valueName} cleared.");
            }
            catch (Exception ex)
            {
                log($"Could not clear registry value {valueName}: {ex.Message}");
            }
        }

        private static void BackupFileIfPresent(string sourcePath, string backupRoot, Action<string> log)
        {
            try
            {
                if (!File.Exists(sourcePath))
                {
                    return;
                }

                var destinationPath = Path.Combine(backupRoot, Path.GetFileName(sourcePath));
                File.Copy(sourcePath, destinationPath, overwrite: true);
                log($"Backup created for {Path.GetFileName(sourcePath)} at {destinationPath}.");
            }
            catch (Exception ex)
            {
                log($"Could not back up {sourcePath}: {ex.Message}");
            }
        }

        private static void BackupFilesByPattern(string directoryPath, string pattern, string backupRoot, Action<string> log)
        {
            if (!Directory.Exists(directoryPath))
            {
                return;
            }

            foreach (var file in Directory.GetFiles(directoryPath, pattern, SearchOption.TopDirectoryOnly))
            {
                BackupFileIfPresent(file, backupRoot, log);
            }
        }

        private static string GetRepairLevelLabel(RepairLevel repairLevel)
        {
            return repairLevel switch
            {
                RepairLevel.Basic => "basic",
                RepairLevel.Intermediate => "intermediate",
                RepairLevel.Deep => "deep",
                _ => "custom"
            };
        }

        private static string SanitizePathSegment(string value)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            return new string((value ?? string.Empty).Where(character => !invalidChars.Contains(character)).ToArray());
        }

        private static async Task<bool> ShutdownSteamAsync(string exePath, Action<string> log, CancellationToken cancellationToken)
        {
            var processes = GetRunningSteamProcesses();
            if (processes.Length == 0)
            {
                log("Steam is not running. No shutdown needed.");
                return true;
            }

            log("Requesting Steam shutdown.");

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "-shutdown",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                log($"Steam shutdown request failed: {ex.Message}");
            }

            for (var index = 0; index < SteamShutdownPollCount; index++)
            {
                await Task.Delay(SteamShutdownPollDelayMs, cancellationToken);
                if (GetRunningSteamProcesses().Length == 0)
                {
                    log("Steam shut down cleanly.");
                    return true;
                }
            }

            log("Steam is still running. Forcing remaining processes to close.");
            foreach (var process in GetRunningSteamProcesses())
            {
                try
                {
                    process.Kill(true);
                }
                catch (Exception ex)
                {
                    log($"Failed to terminate Steam process {process.Id}: {ex.Message}");
                }
            }

            await Task.Delay(1000, cancellationToken);
            var stillRunning = GetRunningSteamProcesses().Length > 0;
            if (stillRunning)
            {
                log("Steam still has running processes after forced shutdown.");
                return false;
            }

            log("Steam was closed after forcing remaining processes.");
            return true;
        }

        private static bool StartSteam(string exePath, string arguments, Action<string> log)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    UseShellExecute = true
                });

                log($"Steam startup requested with arguments: {arguments}");
                return true;
            }
            catch (Exception ex)
            {
                log($"Steam could not be launched: {ex.Message}");
                return false;
            }
        }

        private static bool OpenSteamLoginView(Action<string> log)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "steam://open/login",
                    UseShellExecute = true
                });

                log("Steam login screen requested through steam://open/login.");
                return true;
            }
            catch (Exception ex)
            {
                log($"Steam login screen could not be requested: {ex.Message}");
                return false;
            }
        }

        private static async Task<bool> TryFocusSteamLoginWindowAsync(Action<string> log, CancellationToken cancellationToken)
        {
            for (var attempt = 0; attempt < 20; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var loginWindow = GetSteamLoginWindowProcess();
                if (loginWindow != null)
                {
                    var handle = loginWindow.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        NativeMethods.ShowWindowAsync(handle, NativeMethods.SW_RESTORE);
                        NativeMethods.BringWindowToTop(handle);
                        if (NativeMethods.SetForegroundWindow(handle))
                        {
                            log($"Steam login window focused: {loginWindow.MainWindowTitle}.");
                        }
                        else
                        {
                            log($"Steam login window was found but Windows refused foreground activation: {loginWindow.MainWindowTitle}.");
                        }

                        return true;
                    }
                }

                await Task.Delay(500, cancellationToken);
            }

            log("Steam login window was not found to bring it to the foreground.");
            return false;
        }

        private static Process? GetSteamLoginWindowProcess()
        {
            return Process.GetProcessesByName("steamwebhelper")
                .Select(process =>
                {
                    try
                    {
                        process.Refresh();
                        return process;
                    }
                    catch
                    {
                        // TODO: Empty catch block - needs proper error handling.
                        return null;
                    }
                })
                .Where(process => process != null)
                .Select(process => process!)
                .Where(process => process.MainWindowHandle != IntPtr.Zero)
                .Where(process => !string.IsNullOrWhiteSpace(process.MainWindowTitle))
                .OrderByDescending(process => ScoreSteamWindowTitle(process.MainWindowTitle))
                .ThenByDescending(process =>
                {
                    try
                    {
                        return process.StartTime;
                    }
                    catch
                    {
                        // TODO: Empty catch block - needs proper error handling.
                        return DateTime.MinValue;
                    }
                })
                .FirstOrDefault();
        }

        private static int ScoreSteamWindowTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return 0;
            }

            var normalized = title.Trim();
            if (normalized.Contains("iniciar", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("login", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("sign in", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("session", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("sesion", StringComparison.OrdinalIgnoreCase))
            {
                return 3;
            }

            if (normalized.Contains("Steam", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(normalized, "Steam", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            return string.Equals(normalized, "Steam", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private static class NativeMethods
        {
            internal const int SW_RESTORE = 9;

            [DllImport("user32.dll")]
            internal static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

            [DllImport("user32.dll")]
            internal static extern bool SetForegroundWindow(IntPtr hWnd);

            [DllImport("user32.dll")]
            internal static extern bool BringWindowToTop(IntPtr hWnd);
        }

        private static bool UpdateLocalConfigPersonaState(string steamPath, string steamId, int personaState, Action<string> log)
        {
            try
            {
                var steamId32 = TryConvertToSteamId32(steamId);
                if (string.IsNullOrWhiteSpace(steamId32))
                {
                    log($"Could not derive SteamID32 from SteamID64 {steamId}.");
                    return true;
                }

                var localConfigPath = Path.Combine(steamPath, "userdata", steamId32, "config", "localconfig.vdf");
                if (!File.Exists(localConfigPath))
                {
                    log($"localconfig.vdf not found for SteamID {steamId} at {localConfigPath}. Continuing without persona-state update.");
                    return true;
                }

                var localConfigText = File.ReadAllText(localConfigPath, Encoding.UTF8);
                var personaStateValue = personaState.ToString();
                var markerIndex = localConfigText.IndexOf("ePersonaState", StringComparison.OrdinalIgnoreCase);
                if (markerIndex < 0)
                {
                    log("localconfig.vdf does not expose ePersonaState, so no persona-state override was applied.");
                    return true;
                }

                var valueStart = localConfigText.IndexOf(':', markerIndex);
                var valueEnd = localConfigText.IndexOf(',', markerIndex);
                if (valueStart < 0 || valueEnd < 0 || valueEnd <= valueStart)
                {
                    log("localconfig.vdf contains ePersonaState, but its value could not be rewritten safely.");
                    return true;
                }

                valueStart += 1;
                // Se conserva el resto del archivo tal cual y solo se sustituye el numero entre ':' y ','
                // para no perturbar el formato que Steam espera en localconfig.vdf.
                var updatedText = new StringBuilder(localConfigText)
                    .Remove(valueStart, valueEnd - valueStart)
                    .Insert(valueStart, personaStateValue)
                    .ToString();

                File.WriteAllText(localConfigPath, updatedText, new UTF8Encoding(false));
                log($"localconfig.vdf updated for SteamID {steamId} with ePersonaState={personaStateValue}.");
                return true;
            }
            catch (Exception ex)
            {
                log($"Failed to update localconfig.vdf persona state: {ex.Message}");
                return false;
            }
        }

        private static async Task<bool> WaitForSteamStartupAsync(bool offline, Action<string> log, CancellationToken cancellationToken)
        {
            var steamDetected = false;
            var consecutiveSteamPolls = 0;
            var settleDelayMs = offline ? SteamOfflineStartupSettleDelayMs : SteamOnlineStartupSettleDelayMs;

            for (var index = 0; index < SteamStartupPollCount; index++)
            {
                var steamProcesses = Process.GetProcessesByName("steam");
                if (steamProcesses.Length == 0)
                {
                    consecutiveSteamPolls = 0;
                    await Task.Delay(SteamStartupPollDelayMs, cancellationToken);
                    continue;
                }

                consecutiveSteamPolls++;
                if (!steamDetected)
                {
                    steamDetected = true;
                    log("Steam process detected after startup.");
                }

                var hasMainWindow = steamProcesses.Any(process =>
                {
                    try
                    {
                        return process.MainWindowHandle != IntPtr.Zero;
                    }
                    catch
                    {
                        // TODO: Empty catch block - needs proper error handling.
                        return false;
                    }
                });

                var helperDetected = Process.GetProcessesByName("steamwebhelper").Length > 0;
                if (hasMainWindow || helperDetected || consecutiveSteamPolls >= 3)
                {
                    await Task.Delay(settleDelayMs, cancellationToken);
                    log(hasMainWindow || helperDetected
                        ? "Steam bootstrap completed."
                        : "Steam remained alive long enough to continue with the launch.");
                    return true;
                }

                await Task.Delay(SteamStartupPollDelayMs, cancellationToken);
            }

            log("Steam did not become ready before timeout.");
            return false;
        }

        private static async Task<SteamSessionStatus> WaitForSteamSessionReadyAsync(string loginLogPath, long initialCursor, bool offline, Action<string> log, CancellationToken cancellationToken)
        {
            var cursor = initialCursor;
            var status = new SteamSessionStatus();
            var maxPollCount = offline ? SteamOfflineSessionReadyPollCount : SteamOnlineSessionReadyPollCount;

            for (var index = 0; index < maxPollCount; index++)
            {
                var delta = ReadLogDelta(loginLogPath, ref cursor);
                if (!string.IsNullOrWhiteSpace(delta))
                {
                    if (delta.Contains("Start offline - 1", StringComparison.OrdinalIgnoreCase))
                    {
                        status.SawOfflineStart = true;
                    }

                    if (delta.Contains("SetLoginState: Success - OK", StringComparison.OrdinalIgnoreCase))
                    {
                        status.SawSuccess = true;
                    }

                    if (delta.Contains("SetLoginState: WaitingForCredentials - OK", StringComparison.OrdinalIgnoreCase))
                    {
                        status.SawWaitingForCredentials = true;
                    }

                    if (delta.Contains("UI Request: connect", StringComparison.OrdinalIgnoreCase))
                    {
                        status.SawConnectRequest = true;
                    }

                    if (delta.Contains("Received logon failure response", StringComparison.OrdinalIgnoreCase) ||
                        delta.Contains("Access Denied", StringComparison.OrdinalIgnoreCase))
                    {
                        status.SawLogonFailure = true;
                    }

                    if (offline)
                    {
                        if (status.SawOfflineStart && status.SawSuccess)
                        {
                            log("steamui_login.txt confirms that Steam entered offline mode successfully.");
                            status.Success = true;
                            return status;
                        }

                        if (RequiresManualCredentials(status))
                        {
                            log("steamui_login.txt shows credential prompts during the offline bootstrap. Waiting longer because Steam can still transition into offline mode afterwards.");
                        }
                    }
                    else if (status.SawSuccess)
                    {
                        log("steamui_login.txt confirms that Steam finished preparing the selected account.");
                        status.Success = true;
                        return status;
                    }
                    else if (RequiresManualCredentials(status))
                    {
                        log("steamui_login.txt indicates that Steam requested manual credentials instead of completing the online login.");
                        return status;
                    }
                }

                await Task.Delay(SteamSessionReadyPollDelayMs, cancellationToken);
            }

            log(offline
                ? "steamui_login.txt never confirmed a completed offline transition."
                : "steamui_login.txt never confirmed a successful login transition.");

            if (offline && !RequiresManualCredentials(status))
            {
                log("steamui_login.txt did not emit an explicit offline confirmation, but Steam stayed up without credential prompts. Continuing with the offline launch.");
                status.Success = true;
            }

            return status;
        }

        private static async Task<SteamSessionStatus> RetrySteamStartupWithTrimmedAccountNameAsync(
            string exePath,
            string loginLogPath,
            string targetAccountName,
            bool offline,
            Action<string> log,
            CancellationToken cancellationToken)
        {
            var trimmedAccountName = targetAccountName.Trim();
            if (string.Equals(trimmedAccountName, targetAccountName, StringComparison.Ordinal))
            {
                return new SteamSessionStatus();
            }

            if (!await ShutdownSteamAsync(exePath, log, cancellationToken))
            {
                return new SteamSessionStatus();
            }

            if (!UpdateRegistry(trimmedAccountName, log))
            {
                return new SteamSessionStatus();
            }

            var loginLogCursor = GetLogLength(loginLogPath);
            if (!StartSteam(exePath, string.Empty, log))
            {
                return new SteamSessionStatus();
            }

            if (!await WaitForSteamStartupAsync(offline, log, cancellationToken))
            {
                return new SteamSessionStatus();
            }

            var retryStatus = await WaitForSteamSessionReadyAsync(loginLogPath, loginLogCursor, offline, log, cancellationToken);
            if (retryStatus.Success)
            {
                log(offline
                    ? "The trimmed AutoLoginUser fallback completed the offline transition."
                    : "The trimmed AutoLoginUser fallback completed the online login transition.");
                return retryStatus;
            }

            UpdateRegistry(targetAccountName, log);
            log("The trimmed AutoLoginUser fallback did not help. The exact AccountName was restored in the registry for future launches.");
            return retryStatus;
        }

        private static async Task<bool> LaunchGameAsync(string exePath, string consoleLogPath, string appId, Action<string> log, CancellationToken cancellationToken)
        {
            var steamProtocolUri = $"steam://rungameid/{appId}";
            var consoleCursor = GetLogLength(consoleLogPath);

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = steamProtocolUri,
                    UseShellExecute = true
                });

                log($"Game launch forwarded through Steam protocol: {steamProtocolUri}");
                if (await WaitForGameLaunchAckAsync(consoleLogPath, consoleCursor, appId, "protocol", log, cancellationToken))
                {
                    return true;
                }

                log($"Steam protocol launch did not produce a launch acknowledgement for AppID {appId}. Retrying with -applaunch.");
            }
            catch (Exception ex)
            {
                log($"Steam protocol launch failed: {ex.Message}");
            }

            try
            {
                consoleCursor = GetLogLength(consoleLogPath);
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = $"-applaunch {appId}",
                    UseShellExecute = true
                });

                log($"Game launch retried via steam.exe -applaunch {appId}");
                return await WaitForGameLaunchAckAsync(consoleLogPath, consoleCursor, appId, "applaunch", log, cancellationToken);
            }
            catch (Exception ex)
            {
                log($"Fallback applaunch failed: {ex.Message}");
                return false;
            }
        }

        private static async Task<bool> WaitForGameLaunchAckAsync(string consoleLogPath, long initialCursor, string appId, string source, Action<string> log, CancellationToken cancellationToken)
        {
            var cursor = initialCursor;
            var processMarker = $"Game process added : AppID {appId}";
            var appIdMarker = $"AppID {appId}";

            for (var index = 0; index < SteamLaunchAckPollCount; index++)
            {
                var delta = ReadLogDelta(consoleLogPath, ref cursor);
                if (!string.IsNullOrWhiteSpace(delta))
                {
                    foreach (var rawLine in delta.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!rawLine.Contains(appIdMarker, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (rawLine.Contains("LaunchApp failed", StringComparison.OrdinalIgnoreCase) ||
                            rawLine.Contains("changed task to Failed", StringComparison.OrdinalIgnoreCase))
                        {
                            log($"console_log.txt reported a failed {source} launch for AppID {appId}: {rawLine.Trim()}");
                            return false;
                        }

                        if (rawLine.Contains(processMarker, StringComparison.OrdinalIgnoreCase) ||
                            rawLine.Contains("changed task to CreatingProcess", StringComparison.OrdinalIgnoreCase) ||
                            rawLine.Contains("changed task to Completed", StringComparison.OrdinalIgnoreCase))
                        {
                            log($"console_log.txt confirmed the {source} launch path for AppID {appId}.");
                            return true;
                        }
                    }
                }

                await Task.Delay(SteamLaunchAckPollDelayMs, cancellationToken);
            }

            log($"console_log.txt did not confirm the {source} launch path for AppID {appId} within the timeout.");
            return false;
        }

        private static bool UpdateRegistry(string accountName, Action<string> log)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Valve\Steam");
                if (key == null)
                {
                    log("Could not open the Steam registry key.");
                    return false;
                }

                key.SetValue("AutoLoginUser", accountName);
                key.SetValue("RememberPassword", 1);
                log($"Registry updated for account {FormatValueForLog(accountName)}.");
                return true;
            }
            catch (Exception ex)
            {
                log($"Failed to update Steam registry values: {ex.Message}");
                return false;
            }
        }

        private static bool UpdateConfigVdfUserChooser(ISteamVdfBackupService vdfBackupService, string steamPath, bool alwaysShowUserChooser, Action<string> log)
        {
            try
            {
                var configPath = Path.Combine(steamPath, "config", "config.vdf");
                if (!File.Exists(configPath))
                {
                    log("config.vdf was not found. Continuing without AlwaysShowUserChooser override.");
                    return true;
                }

                // Realizar copia de seguridad automática antes de mutar config.vdf
                vdfBackupService.CreateBackup(steamPath, log);

                var originalText = File.ReadAllText(configPath, Encoding.UTF8);
                var newline = originalText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                var lines = originalText.Replace("\r\n", "\n").Split('\n').ToList();
                var chooserValue = alwaysShowUserChooser ? "1" : "0";

                // config.vdf se modifica por texto para preservar la estructura VDF y solo tocar la propiedad
                // AlwaysShowUserChooser dentro del bloque "Steam".
                var chooserIndex = lines.FindIndex(line => line.Contains("\"AlwaysShowUserChooser\"", StringComparison.Ordinal));
                if (chooserIndex >= 0)
                {
                    var chooserIndent = new string(lines[chooserIndex].TakeWhile(char.IsWhiteSpace).ToArray());
                    lines[chooserIndex] = $"{chooserIndent}\"AlwaysShowUserChooser\"\t\t\"{chooserValue}\"";
                    File.WriteAllText(configPath, string.Join(newline, lines), new UTF8Encoding(false));
                    log($"config.vdf updated with AlwaysShowUserChooser={chooserValue}.");
                    return true;
                }

                var steamLineIndex = lines.FindIndex(line => string.Equals(line.Trim(), "\"Steam\"", StringComparison.Ordinal));
                if (steamLineIndex < 0)
                {
                    log("config.vdf does not contain a Steam block. Continuing without AlwaysShowUserChooser override.");
                    return true;
                }

                var openBraceIndex = -1;
                for (var index = steamLineIndex + 1; index < lines.Count; index++)
                {
                    var trimmed = lines[index].Trim();
                    if (trimmed.Length == 0)
                    {
                        continue;
                    }

                    if (trimmed == "{")
                    {
                        openBraceIndex = index;
                    }

                    break;
                }

                if (openBraceIndex < 0)
                {
                    log("config.vdf contains a Steam block, but its opening brace could not be located safely. Continuing without AlwaysShowUserChooser override.");
                    return true;
                }

                var steamIndent = new string(lines[steamLineIndex].TakeWhile(char.IsWhiteSpace).ToArray());
                var propertyIndent = $"{steamIndent}\t\t";
                lines.Insert(openBraceIndex + 1, $"{propertyIndent}\"AlwaysShowUserChooser\"\t\t\"{chooserValue}\"");
                File.WriteAllText(configPath, string.Join(newline, lines), new UTF8Encoding(false));
                log($"config.vdf updated with AlwaysShowUserChooser={chooserValue}.");
                return true;
            }
            catch (Exception ex)
            {
                log($"Failed to update config.vdf: {ex.Message}");
                return true;
            }
        }

        private static Process[] GetRunningSteamProcesses()
        {
            return SteamUserProcessNames
                .SelectMany(Process.GetProcessesByName)
                .GroupBy(process => process.Id)
                .Select(group => group.First())
                .ToArray();
        }

        private static bool HasAnyLoginUsersDocument(string steamPath)
        {
            var primaryPath = Path.Combine(steamPath, "config", "loginusers.vdf");
            var backupPath = primaryPath + "_last";
            return File.Exists(primaryPath) || File.Exists(backupPath);
        }

        private static string BuildSuccessMessage(string gameName, SteamAccountModel account, bool offline, bool steamOnly)
        {
            var accountLabel = GetAccountLabel(account);
            if (steamOnly)
            {
                return $"Steam se abrió para {accountLabel} en {(offline ? "modo sin conexión" : "modo en línea")}.";
            }

            return string.IsNullOrWhiteSpace(gameName)
                ? $"Se solicitó iniciar Steam para {accountLabel} en {(offline ? "modo sin conexión" : "modo en línea")}."
                : $"Se está iniciando {gameName} para {accountLabel} en {(offline ? "modo sin conexión" : "modo en línea")}.";
        }

        private static string GetAccountLabel(SteamAccountModel account)
        {
            return string.IsNullOrWhiteSpace(account.Name) ? account.AccountName : account.Name;
        }

        private static long GetLogLength(string path)
        {
            try
            {
                return File.Exists(path) ? new FileInfo(path).Length : 0L;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return 0L;
            }
        }

        private static string ReadLogDelta(string path, ref long cursor)
        {
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (stream.Length < cursor)
            {
                cursor = 0L;
            }

            stream.Seek(cursor, SeekOrigin.Begin);
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            var delta = reader.ReadToEnd();
            cursor = stream.Position;
            return delta;
        }

        private static string TryConvertToSteamId32(string steamId64)
        {
            if (!long.TryParse(steamId64, out var parsedSteamId64))
            {
                return string.Empty;
            }

            var steamId32 = parsedSteamId64 - SteamId64Offset;
            return steamId32 > 0 ? steamId32.ToString() : string.Empty;
        }

        private static string FormatValueForLog(string value)
        {
            return $"'{value}' (len {value.Length})";
        }

        private static bool HasTrailingWhitespace(string value)
        {
            return !string.IsNullOrEmpty(value) && value.Length != value.TrimEnd().Length;
        }

        private static bool RequiresManualCredentials(SteamSessionStatus status)
        {
            return status.SawWaitingForCredentials || status.SawConnectRequest || status.SawLogonFailure;
        }

        private static string BuildOnlineFailureMessage(PreparationState preparationState, SteamSessionStatus sessionStatus)
        {
            if (RequiresManualCredentials(sessionStatus))
            {
                var message = "La sesión local guardada no parece válida para autologin. Steam solicitó credenciales manuales. En modo sin conexión sí puede abrir porque todavía existe estado local sin conexión reutilizable.";
                if (!preparationState.AllowAutoLoginEnabled)
                {
                    message += " Steam marca esta cuenta con AllowAutoLogin=0.";
                }

                return message;
            }

            return "Steam no confirmó que la cuenta seleccionada terminara de iniciar sesión.";
        }

        private static string BuildOfflineFailureMessage(PreparationState preparationState, SteamSessionStatus sessionStatus)
        {
            if (RequiresManualCredentials(sessionStatus))
            {
                var message = "Steam solicitó credenciales manuales mientras intentaba preparar el modo sin conexión. Antes este caso podía abrir en sin conexión, así que esto indica que Steam no reutilizó correctamente el estado local sin conexión guardado.";
                if (!preparationState.AllowAutoLoginEnabled)
                {
                    message += " Steam marca esta cuenta con AllowAutoLogin=0.";
                }

                return message;
            }

            return "Steam no confirmó el modo sin conexión para la cuenta seleccionada.";
        }

        /// <summary>
        /// Resume el estado de preparacion previo a iniciar Steam para el flujo offline.
        /// </summary>
        private sealed class PreparationState
        {
            /// <summary>
            /// Indica si la cuenta objetivo existe en <c>loginusers.vdf</c>.
            /// </summary>
            public bool TargetAccountFound { get; set; }

            /// <summary>
            /// Obtiene o establece el nombre visible de la cuenta objetivo.
            /// </summary>
            public string TargetAccountName { get; set; } = string.Empty;

            /// <summary>
            /// Indica si la configuracion actual permite que Steam use el autologin esperado por el flujo.
            /// </summary>
            public bool AllowAutoLoginEnabled { get; set; }

            /// <summary>
            /// Indica si la seleccion de cuenta ya estaba preparada antes de intervenir archivos locales.
            /// </summary>
            public bool SelectionAlreadyPrepared { get; set; }

            /// <summary>
            /// Indica si el registro de Windows ya apuntaba a la cuenta objetivo.
            /// </summary>
            public bool RegistryAlreadyPrepared { get; set; }
        }

        /// <summary>
        /// Acumula las senales observadas en el log de Steam mientras se espera la entrada a modo offline.
        /// </summary>
        private sealed class SteamSessionStatus
        {
            /// <summary>
            /// Indica si el conjunto de senales observadas permite considerar el flujo como satisfactorio.
            /// </summary>
            public bool Success { get; set; }

            /// <summary>
            /// Indica si se detecto el arranque explicito del modo sin conexion.
            /// </summary>
            public bool SawOfflineStart { get; set; }

            /// <summary>
            /// Indica si el log reporto una confirmacion generica de exito.
            /// </summary>
            public bool SawSuccess { get; set; }

            /// <summary>
            /// Indica si Steam quedo esperando credenciales en lugar de entrar offline.
            /// </summary>
            public bool SawWaitingForCredentials { get; set; }

            /// <summary>
            /// Indica si Steam intento reconectarse a los servicios online.
            /// </summary>
            public bool SawConnectRequest { get; set; }

            /// <summary>
            /// Indica si se observo un fallo de autenticacion durante la transicion.
            /// </summary>
            public bool SawLogonFailure { get; set; }
        }
    }
}
