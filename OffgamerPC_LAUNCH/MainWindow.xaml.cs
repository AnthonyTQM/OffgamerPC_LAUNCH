using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DownloadableFixProgressEventArgs = OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models.DownloadProgressEventArgs;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Models;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Services;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Services;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Models;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Services;
using OffgamerPC_LAUNCH.UbisoftOffline.Models;
using OffgamerPC_LAUNCH.UbisoftOffline.Services;
using WpfApplication = System.Windows.Application;
using WpfClipboard = System.Windows.Clipboard;
using WpfMessageBox = OffgamerPC_LAUNCH.UI.CustomMessageBox;
using WinForms = System.Windows.Forms;

namespace OffgamerPC_LAUNCH
{
    /// <summary>
    /// Ventana principal del launcher que une la UI HTML/JS en WebView2 con los servicios locales de Steam y soluciones.
    /// </summary>
    /// <remarks>
    /// Esta clase es el puente bidireccional entre el frontend y el backend de escritorio: recibe mensajes JSON desde
    /// <c>window.chrome.webview.postMessage</c>, ejecuta operaciones nativas y vuelve a publicar snapshots o notificaciones.
    /// </remarks>
    public partial class MainWindow : Window, Handlers.IMainWindowContext
    {
        private const string Rd2DownloadableFixId = "rdr2-es-latam";
        private const string Rd2SteamAppId = "1174180";

        private class WindowWrapper : WinForms.IWin32Window
        {
            public IntPtr Handle { get; }
            public WindowWrapper(IntPtr handle) { Handle = handle; }
        }
        private const string TrustedWebViewHost = "appassets";
        private const string WebViewBridgeLogSource = "webview-bridge";

        private static readonly HashSet<string> KnownBridgeActions = new(StringComparer.Ordinal)
        {
            "switch",
            "repairAccount",
            "deleteAccount",
            "createAccountShortcut",
            "clearLauncherCache",
            "getGames",
            "launchGame",
            "activateDenuvoGame",
            "openFolder",
            "createShortcut",
            "openInSteam",
            "openSteamAccountLogin",
            "uninstallGame",
            "copyClipboard",
            "openWebsite",
            "assignAccount",
            "clearAccount",
            "saveSettings",
            "getUbisoftOfflineState",
            "activateUbisoftOffline",
            "restoreUbisoftConnection",
            "saveUbisoftOfflineConfig",
            "resetUbisoftOfflineConfig",
            "runUbisoftOfflineDiagnostics",
            "testUbisoftOfflineDetection",
            "getAc1PatchState",
            "getRd2SolutionState",
            "getDownloadableFixesState",
            "detectRd2SolutionGameDir",
            "browseRd2SolutionGameDir",
            "applyRd2Solution",
            "saveRd2SolutionConfig",
            "resetRd2SolutionConfig",
            "refreshDownloadableFixesCatalog",
            "saveDownloadableFixesConfig",
            "resetDownloadableFixesConfig",
            "saveDownloadableFixGameDir",
            "clearDownloadableFixGameDir",
            "browseDownloadableFixGameDir",
            "applyDownloadableFix",
            "applyAc1Patch",
            "undoAc1Patch",
            "runAc1PatchDiagnostics",
            "saveAc1PatchConfig",
            "resetAc1PatchConfig",
            "backupGameUserData",
            "restoreGameUserData",
            "copyGameUserData",
            "minimizeWindow",
            "toggleMaximizeWindow",
            "closeWindow",
            "startDrag",
            "switchEpicAccount",
            "switchEaAccount",
            "getEpicAccounts",
            "getEaAccounts",
            "openEpicAccountLogin",
            "openEaAccountLogin",
            "browseEpicPath",
            "browseEaPath",
            "deleteEpicAccount",
            "deleteEaAccount",
            "getVdfBackups",
            "restoreVdfBackup",
            "getBackupSyncConfig",
            "saveBackupSyncConfig",
            "testSyncConnection",
            "browseBackupSyncLocalPath",
            "startBackupSyncOAuth",
            "browseGameSavePath",
            "updateGameSavePath",
            "browseGlobalBackupDestination",
            "updateGlobalBackupDestination",
            "checkForUpdates"
        };

        private static readonly Dictionary<string, string[]> RequiredBridgeStringFields = new(StringComparer.Ordinal)
        {
            ["switch"] = ["steamId"],
            ["repairAccount"] = ["steamId"],
            ["deleteAccount"] = ["steamId"],
            ["createAccountShortcut"] = ["steamId"],
            ["launchGame"] = ["appId"],
            ["activateDenuvoGame"] = ["appId"],
            ["openFolder"] = ["path"],
            ["createShortcut"] = ["name", "appId", "steamId"],
            ["openInSteam"] = ["appId"],
            ["uninstallGame"] = ["appId"],
            ["copyClipboard"] = ["text"],
            ["openWebsite"] = ["url"],
            ["assignAccount"] = ["appId", "steamId"],
            ["clearAccount"] = ["appId"],
            ["saveDownloadableFixGameDir"] = ["fixId", "gameDir"],
            ["clearDownloadableFixGameDir"] = ["fixId"],
            ["browseDownloadableFixGameDir"] = ["fixId"],
            ["applyDownloadableFix"] = ["fixId"],
            ["backupGameUserData"] = ["appId", "steamId"],
            ["restoreGameUserData"] = ["appId", "steamId"],
            ["copyGameUserData"] = ["appId", "sourceSteamId", "targetSteamId"],
            ["switchEpicAccount"] = ["accountId"],
            ["switchEaAccount"] = ["accountId"],
            ["deleteEpicAccount"] = ["accountId"],
            ["deleteEaAccount"] = ["accountId"],
            ["restoreVdfBackup"] = ["timestamp"],
            ["browseGameSavePath"] = ["appId"],
            ["updateGameSavePath"] = ["appId", "savePath"],
            ["updateGlobalBackupDestination"] = ["destinationPath"]
        };

        private static readonly Dictionary<string, string[]> RequiredBridgeObjectFields = new(StringComparer.Ordinal)
        {
            ["saveSettings"] = ["settings"],
            ["saveUbisoftOfflineConfig"] = ["config"],
            ["saveDownloadableFixesConfig"] = ["config"],
            ["saveAc1PatchConfig"] = ["config"],
            ["saveRd2SolutionConfig"] = ["config"],
            ["saveBackupSyncConfig"] = ["config"]
        };

        private static readonly Dictionary<string, string[]> OptionalBridgeBooleanFields = new(StringComparer.Ordinal)
        {
            ["switch"] = ["offline"],
            ["launchGame"] = ["offline"],
            ["activateDenuvoGame"] = ["offline"],
            ["switchEpicAccount"] = ["offline"],
            ["switchEaAccount"] = ["offline"]
        };

        private static readonly Dictionary<string, string[]> OptionalBridgeIntegerFields = new(StringComparer.Ordinal)
        {
            ["switch"] = ["personaState"],
            ["createAccountShortcut"] = ["personaState"],
            ["launchGame"] = ["personaState"],
            ["activateDenuvoGame"] = ["personaState"]
        };

        public string? SteamPath { get; private set; } = string.Empty;
        private readonly ISteamGameDetectionService _gameService;
        private readonly IGameActionService _gameActionService;
        private readonly IGameAccountResolverService _gameAccountResolver;
        private readonly ISteamAccountService _steamAccountService;
        private readonly ISteamLoginUsersStore _loginUsersStore;
        private readonly IShortcutService _shortcutService;
        private readonly ILaunchArgumentHandler _launchArgumentHandler;
        private readonly IGameLaunchCoordinatorService _gameLaunchCoordinator;
        private readonly IOfflineLaunchService _offlineLaunchService;
        private readonly ILauncherLogService _launcherLogService;
        private readonly ISteamVdfBackupService _vdfBackupService;
        private readonly IBackupSyncService _backupSyncService;
        private readonly ILauncherUpdateService _launcherUpdateService;
        private readonly IArtworkCacheService _artworkCacheService;
        private readonly LauncherSettingsService _launcherSettingsService;
        private readonly GameUserDataService _gameUserDataService;
        private readonly TrayManagerService _trayManagerService;
        private readonly IUbisoftOfflineService _ubisoftOfflineService;
        private readonly IAc1PatchService _ac1PatchService;
        private readonly IDownloadableFixesCatalogService _downloadableFixesCatalogService;
        private readonly IRd2SolutionService _rd2SolutionService;
        private readonly GameSaveBackupService _gameSaveBackupService;
        private LaunchRequest? _startupLaunchRequest;
        private readonly Handlers.AccountWebHandler _accountWebHandler;
        private readonly Handlers.GameWebHandler _gameWebHandler;
        private readonly Handlers.SolutionWebHandler _solutionWebHandler;
        private readonly Handlers.EpicEaWebHandler _epicEaWebHandler;
        private readonly IGameLaunchFlowService _gameLaunchFlowService;
        private bool _domContentLoaded;
        private CoreWebView2DevToolsProtocolEventReceiver? _webViewLogReceiver;
        private readonly object _gameScanLock = new();
        private Task<GameDetectionResult>? _gameScanTask;
        private readonly SemaphoreSlim _steamWorkflowLock = new(1, 1);
        public SemaphoreSlim SteamWorkflowLock => _steamWorkflowLock;
        private CancellationTokenSource? _steamWorkflowCancellation;
        public CancellationTokenSource? SteamWorkflowCancellation { get => _steamWorkflowCancellation; set => _steamWorkflowCancellation = value; }
        private readonly object _steamAccountWatcherSync = new();
        private FileSystemWatcher? _steamAccountWatcher;
        private CancellationTokenSource? _steamAccountRefreshCancellation;
        private IReadOnlyList<SteamAccountModel> _cachedAccounts = Array.Empty<SteamAccountModel>();
        private LauncherSettingsModel _launcherSettings = new();
        public LauncherSettingsModel LauncherSettings => _launcherSettings;
        private readonly bool _trayStartupRequested;
        private bool _allowWindowClose;
        private bool _isApplyingUpdate;
        private bool _automaticUpdateCheckStarted;
        private string _lastPromptedUpdateVersion = string.Empty;
        private readonly SemaphoreSlim _updateCheckLock = new(1, 1);

        /// <summary>
        /// Inicializa la ventana principal, compone los servicios locales y arranca la sincronizacion inicial con la UI.
        /// </summary>
        public MainWindow(
            ILauncherLogService launcherLogService,
            IArtworkCacheService artworkCacheService,
            ISteamLoginUsersStore loginUsersStore,
            IGameAccountResolverService gameAccountResolver,
            ISteamAccountService steamAccountService,
            LauncherSettingsService launcherSettingsService,
            GameUserDataService gameUserDataService,
            IUbisoftOfflineService ubisoftOfflineService,
            IAc1PatchService ac1PatchService,
            IDownloadableFixesCatalogService downloadableFixesCatalogService,
            IRd2SolutionService rd2SolutionService,
            IGameArtworkService gameArtworkService,
            ISteamGameDetectionService gameService,
            IGameActionService gameActionService,
            IShortcutService shortcutService,
            ILaunchArgumentHandler launchArgumentHandler,
            IOfflineLaunchService offlineLaunchService,
            ISteamVdfBackupService vdfBackupService,
            IBackupSyncService backupSyncService,
            ILauncherUpdateService launcherUpdateService,
            IGameLaunchCoordinatorService gameLaunchCoordinator,
            IInstallFolderArtworkResolver installFolderArtworkResolver,
            IEpicAccountSwitcher epicAccountSwitcher,
            IEaAccountSwitcher eaAccountSwitcher,
            GameSaveBackupService gameSaveBackupService)
        {
            InitializeComponent();

            _launcherLogService = launcherLogService;
            _vdfBackupService = vdfBackupService;
            _backupSyncService = backupSyncService;
            _launcherUpdateService = launcherUpdateService;
            _artworkCacheService = artworkCacheService;
            _loginUsersStore = loginUsersStore;
            _gameAccountResolver = gameAccountResolver;
            _steamAccountService = steamAccountService;
            _launcherSettingsService = launcherSettingsService;
            _gameUserDataService = gameUserDataService;
            _gameSaveBackupService = gameSaveBackupService;

            _ubisoftOfflineService = ubisoftOfflineService;
            _ubisoftOfflineService.StateChanged += UbisoftOfflineService_StateChanged;

            _ac1PatchService = ac1PatchService;
            _ac1PatchService.StateChanged += Ac1PatchService_StateChanged;

            _downloadableFixesCatalogService = downloadableFixesCatalogService;
            _downloadableFixesCatalogService.StateChanged += DownloadableFixesCatalogService_StateChanged;
            _downloadableFixesCatalogService.DownloadProgressChanged += DownloadableFixesCatalogService_DownloadProgressChanged;

            _rd2SolutionService = rd2SolutionService;
            _rd2SolutionService.StateChanged += Rd2SolutionService_StateChanged;

            _gameService = gameService;
            _gameActionService = gameActionService;
            _shortcutService = shortcutService;
            _launchArgumentHandler = launchArgumentHandler;
            _offlineLaunchService = offlineLaunchService;
            _gameLaunchCoordinator = gameLaunchCoordinator;
            _gameLaunchFlowService = new GameLaunchFlowService(
                this,
                _gameLaunchCoordinator,
                _gameAccountResolver,
                _steamAccountService,
                _offlineLaunchService,
                _gameService,
                installFolderArtworkResolver,
                _gameUserDataService);

            _accountWebHandler = new Handlers.AccountWebHandler(this, _offlineLaunchService, _loginUsersStore, _gameAccountResolver, _steamAccountService, _gameUserDataService, _shortcutService, _gameLaunchFlowService);
            _gameWebHandler = new Handlers.GameWebHandler(this, _gameService, _gameActionService, _shortcutService, _gameLaunchFlowService);
            _solutionWebHandler = new Handlers.SolutionWebHandler(this, _rd2SolutionService, _ac1PatchService, _downloadableFixesCatalogService, _ubisoftOfflineService);
            _epicEaWebHandler = new Handlers.EpicEaWebHandler(this, epicAccountSwitcher, eaAccountSwitcher);
            _ = Task.Run(() => _downloadableFixesCatalogService.AutoRefreshIfEnabled());

            var rawArguments = Environment.GetCommandLineArgs().Skip(1).ToArray();
            _trayStartupRequested = rawArguments.Any(arg => string.Equals(arg, "--tray-startup", StringComparison.OrdinalIgnoreCase));
            _launcherSettings = _launcherSettingsService.Load();
            _trayManagerService = new TrayManagerService(HandleTrayAccountSwitchAsync, ShowLauncherFromTray, ExitFromTray);
            _trayManagerService.ApplySettings(_launcherSettings);
            _startupLaunchRequest = _launchArgumentHandler.Parse(rawArguments);
            ApplyWindowIcon();

            Closing += MainWindow_Closing;
            Closed += MainWindow_Closed;
            Loaded += MainWindow_Loaded;

            _launcherLogService.MessageLogged += OnLauncherMessageLogged;

            FindSteamPath();
            ConfigureSteamAccountWatcher();
            _ = InitializeAsync();
        }

        private void ApplyWindowIcon()
        {
            try
            {
                var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot", "icon_cropped.ico");
                if (!File.Exists(iconPath))
                {
                    return;
                }

                using var iconStream = File.OpenRead(iconPath);
                Icon = BitmapFrame.Create(iconStream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            catch
            {
                // Ignora fallos del icono para no bloquear el arranque de la ventana.
            }
        }

        private void FindSteamPath()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                if (key != null)
                {
                    SteamPath = key.GetValue("SteamPath")?.ToString()?.Replace("/", "\\");
                }
            }
            catch
            {
                // FindSteamPath failed to read registry. Falling back to default or empty path.
            }
        }

        private static void ResetWebViewCacheIfRequested()
        {
            try
            {
                if (!File.Exists(LauncherPaths.WebViewResetFlagPath))
                {
                    return;
                }

                if (Directory.Exists(LauncherPaths.WebViewCacheRoot))
                {
                    Directory.Delete(LauncherPaths.WebViewCacheRoot, recursive: true);
                }

                Directory.CreateDirectory(LauncherPaths.WebViewCacheRoot);
                File.Delete(LauncherPaths.WebViewResetFlagPath);
            }
            catch (Exception ex)
            {
                try
                {
                    var eventLog = new System.Diagnostics.EventLog("Application") { Source = "Application Error" };
                    eventLog.WriteEntry($"OffgamerPC Launcher: Failed to reset WebView cache: {ex.Message}", System.Diagnostics.EventLogEntryType.Warning);
                }
                catch { }
            }
        }

        private async Task InitializeAsync()
        {
            try
            {
                ResetWebViewCacheIfRequested();
                var env = await CoreWebView2Environment.CreateAsync(
                    null,
                    LauncherPaths.WebViewCacheRoot);

                await webView.EnsureCoreWebView2Async(env);

                webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "appassets",
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot"),
                    CoreWebView2HostResourceAccessKind.Allow);

                webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    _artworkCacheService.HostName,
                    _artworkCacheService.CacheRoot,
                    CoreWebView2HostResourceAccessKind.Allow);

                if (!string.IsNullOrEmpty(SteamPath))
                {
                    var avatarCache = Path.Combine(SteamPath, "config", "avatarcache");
                    if (Directory.Exists(avatarCache))
                    {
                        webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                            "steamavatars",
                            avatarCache,
                            CoreWebView2HostResourceAccessKind.Allow);
                    }

                    var appCache = Path.Combine(SteamPath, "appcache");
                    if (Directory.Exists(appCache))
                    {
                        webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                            "appcache",
                            appCache,
                            CoreWebView2HostResourceAccessKind.Allow);
                    }
                }

                webView.CoreWebView2.WebMessageReceived += WebMessageReceived;
                try
                {
                    await webView.CoreWebView2.CallDevToolsProtocolMethodAsync("Log.enable", "{}");
                    _webViewLogReceiver = webView.CoreWebView2.GetDevToolsProtocolEventReceiver("Log.entryAdded");
                    _webViewLogReceiver.DevToolsProtocolEventReceived += (_, args) =>
                    {
                        _launcherLogService.Log("webview-console", args.ParameterObjectAsJson);
                    };
                }
                catch (Exception ex)
                {
                    _launcherLogService.Log("webview-console-error", $"No se pudo habilitar el logging de CDP: {ex.Message}");
                }

                webView.CoreWebView2.DOMContentLoaded += async (_, _) =>
                {
                    _domContentLoaded = true;
                    SendAccountsToWeb();
                    SendSettingsToWeb();
                    SendUpdateStatus("current", "La aplicacion esta actualizada.");
                    await ProcessStartupLaunchRequestAsync();

                    if (!_automaticUpdateCheckStarted)
                    {
                        _automaticUpdateCheckStarted = true;
                        _ = CheckForUpdatesAsync(
                            showCurrentMessage: false,
                            promptToInstall: !_trayStartupRequested);
                    }
                };
                webView.CoreWebView2.Navigate($"https://appassets/index.html?v={DateTime.UtcNow.Ticks}");
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"No se pudo inicializar la interfaz integrada: {ex.Message}");
            }
        }

        public void SendAccountsToWeb(bool silentFailure = false)
        {
            if (!TryLoadAccounts(out var accounts, out var errorMessage))
            {
                if (!silentFailure)
                {
                    WpfMessageBox.Show("Error al leer las cuentas: " + errorMessage);
                }

                return;
            }

            _cachedAccounts = accounts;
            _trayManagerService.UpdateAccounts(_cachedAccounts);
            PostMessageToWeb(new
            {
                type = "accounts",
                data = _cachedAccounts
            });
        }

        private void SendSettingsToWeb()
        {
            PostMessageToWeb(new
            {
                type = "settings",
                data = _launcherSettings
            });
        }

        private void OnLauncherMessageLogged(string source, string message)
        {
            var logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {message}";
            InvokeOnUIThread(() =>
            {
                if (_domContentLoaded)
                {
                    PostMessageToWeb(new
                    {
                        type = "backendLog",
                        log = logLine
                    });
                }
            });
        }

        public void InvokeOnUIThread(Action action)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(action);
            }
            else
            {
                action();
            }
        }

        private void SendUbisoftOfflineToWeb()
        {
            PostMessageToWeb(new
            {
                type = "ubisoftOffline",
                data = _ubisoftOfflineService.GetSnapshot()
            });
        }

        private void UbisoftOfflineService_StateChanged(object? sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SendUbisoftOfflineToWeb));
                return;
            }

            SendUbisoftOfflineToWeb();
        }

        private void SendAc1PatchToWeb()
        {
            PostMessageToWeb(new
            {
                type = "ac1Patch",
                data = _ac1PatchService.GetSnapshot()
            });
        }

        private void Ac1PatchService_StateChanged(object? sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SendAc1PatchToWeb));
                return;
            }

            SendAc1PatchToWeb();
        }

        private void SendRd2SolutionToWeb()
        {
            PostMessageToWeb(new
            {
                type = "rd2Solution",
                data = _rd2SolutionService.GetSnapshot()
            });
        }

        private void Rd2SolutionService_StateChanged(object? sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SendRd2SolutionToWeb));
                return;
            }

            SendRd2SolutionToWeb();
        }

        private void SendDownloadableFixesToWeb()
        {
            PostMessageToWeb(new
            {
                type = "downloadableFixes",
                data = _downloadableFixesCatalogService.GetSnapshot()
            });
        }

        private void DownloadableFixesCatalogService_StateChanged(object? sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(SendDownloadableFixesToWeb));
                return;
            }

            SendDownloadableFixesToWeb();
        }

        private void DownloadableFixesCatalogService_DownloadProgressChanged(object? sender, DownloadableFixProgressEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<object?, DownloadableFixProgressEventArgs>(DownloadableFixesCatalogService_DownloadProgressChanged), sender, e);
                return;
            }

            PostMessageToWeb(new
            {
                type = "downloadProgress",
                data = new
                {
                    fixId = e.FixId,
                    progressPercentage = e.ProgressPercentage,
                    bytesReceived = e.BytesReceived,
                    totalBytes = e.TotalBytes
                }
            });
        }

        private async Task ExecuteUbisoftOfflineActionAsync(Func<UbisoftOfflineCommandResult> action)
        {
            UbisoftOfflineCommandResult result;

            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"No se pudo completar la accion de Ubisoft Offline: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                ShowToast(result.Message);
            }
        }

        private async Task ExecuteAc1PatchActionAsync(Func<Ac1PatchCommandResult> action)
        {
            Ac1PatchCommandResult result;

            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"No se pudo completar la accion del parche AC1: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                ShowToast(result.Message);
            }
        }

        private async Task ExecuteRd2SolutionActionAsync(Func<Rd2SolutionCommandResult> action)
        {
            Rd2SolutionCommandResult result;

            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"No se pudo completar la solucion de RD2: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                ShowToast(result.Message);
            }
        }

        private async Task<Rd2SolutionCommandResult?> RunRd2SolutionCommandAsync(
            Func<Rd2SolutionCommandResult> action,
            string failureContext)
        {
            try
            {
                return await Task.Run(action);
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"{failureContext}: {ex.Message}");
                return null;
            }
        }

        private async Task<DownloadableFixesCommandResult?> RunDownloadableFixesCommandAsync(
            Func<DownloadableFixesCommandResult> action,
            string failureContext)
        {
            try
            {
                return await Task.Run(action);
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"{failureContext}: {ex.Message}");
                return null;
            }
        }

        private bool TryLoadAccounts(out IReadOnlyList<SteamAccountModel> accounts, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(SteamPath))
            {
                accounts = Array.Empty<SteamAccountModel>();
                return true;
            }

            try
            {
                accounts = _steamAccountService.GetAccounts(SteamPath);
                return true;
            }
            catch (Exception ex)
            {
                accounts = _cachedAccounts;
                errorMessage = ex.Message;
                return false;
            }
        }

        private void ConfigureSteamAccountWatcher()
        {
            DisposeSteamAccountWatcher();

            if (string.IsNullOrWhiteSpace(SteamPath))
            {
                return;
            }

            var configPath = Path.Combine(SteamPath, "config");
            if (!Directory.Exists(configPath))
            {
                return;
            }

            _steamAccountWatcher = new FileSystemWatcher(configPath, "loginusers.vdf")
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.Size
            };

            _steamAccountWatcher.Changed += OnSteamAccountStoreChanged;
            _steamAccountWatcher.Created += OnSteamAccountStoreChanged;
            _steamAccountWatcher.Deleted += OnSteamAccountStoreChanged;
            _steamAccountWatcher.Renamed += OnSteamAccountStoreChanged;
            _steamAccountWatcher.EnableRaisingEvents = true;
        }

        private void DisposeSteamAccountWatcher()
        {
            CancellationTokenSource? refreshCancellation = null;

            lock (_steamAccountWatcherSync)
            {
                refreshCancellation = _steamAccountRefreshCancellation;
                _steamAccountRefreshCancellation = null;
            }

            refreshCancellation?.Cancel();
            refreshCancellation?.Dispose();

            if (_steamAccountWatcher == null)
            {
                return;
            }

            _steamAccountWatcher.EnableRaisingEvents = false;
            _steamAccountWatcher.Changed -= OnSteamAccountStoreChanged;
            _steamAccountWatcher.Created -= OnSteamAccountStoreChanged;
            _steamAccountWatcher.Deleted -= OnSteamAccountStoreChanged;
            _steamAccountWatcher.Renamed -= OnSteamAccountStoreChanged;
            _steamAccountWatcher.Dispose();
            _steamAccountWatcher = null;
        }

        private void OnSteamAccountStoreChanged(object sender, FileSystemEventArgs e)
        {
            ScheduleSteamAccountRefresh();
        }

        private void ScheduleSteamAccountRefresh(int delayMilliseconds = 1200)
        {
            CancellationTokenSource? previousCancellation = null;
            CancellationTokenSource refreshCancellation;
            CancellationToken refreshToken;

            lock (_steamAccountWatcherSync)
            {
                previousCancellation = _steamAccountRefreshCancellation;
                previousCancellation?.Cancel();
                _steamAccountRefreshCancellation = new CancellationTokenSource();
                refreshCancellation = _steamAccountRefreshCancellation;
                refreshToken = refreshCancellation.Token;
            }

            previousCancellation?.Dispose();

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delayMilliseconds, refreshToken);

                    for (var attempt = 0; attempt < 5; attempt++)
                    {
                        refreshToken.ThrowIfCancellationRequested();

                        var refreshed = await Dispatcher.InvokeAsync(TryRefreshAccountsFromExternalChange);
                        if (refreshed)
                        {
                            return;
                        }

                        await Task.Delay(700, refreshToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Intentional: Background refresh was cancelled by a newer request.
                }
                finally
                {
                    var disposeCurrentCancellation = false;

                    lock (_steamAccountWatcherSync)
                    {
                        if (ReferenceEquals(_steamAccountRefreshCancellation, refreshCancellation))
                        {
                            _steamAccountRefreshCancellation = null;
                            disposeCurrentCancellation = true;
                        }
                    }

                    if (disposeCurrentCancellation)
                    {
                        refreshCancellation.Dispose();
                    }
                }
            });
        }

        private bool TryRefreshAccountsFromExternalChange()
        {
            if (!TryLoadAccounts(out var accounts, out _))
            {
                return false;
            }

            _cachedAccounts = accounts;
            _trayManagerService.UpdateAccounts(_cachedAccounts);
            PostMessageToWeb(new
            {
                type = "accounts",
                data = _cachedAccounts
            });

            return true;
        }

        /// <summary>
        /// Procesa mensajes JSON enviados desde el frontend y los traduce en operaciones nativas del launcher.
        /// </summary>
        /// <param name="sender">Instancia emisora del evento WebView.</param>
        /// <param name="args">Carga util con el mensaje serializado desde JavaScript.</param>
        private static bool IsTrustedWebMessageSource(string? source)
        {
            if (!Uri.TryCreate(source, UriKind.Absolute, out var sourceUri))
            {
                return false;
            }

            return string.Equals(sourceUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(sourceUri.Host, TrustedWebViewHost, StringComparison.OrdinalIgnoreCase);
        }

        private static string FormatBridgeSourceForLog(string? source)
        {
            if (!Uri.TryCreate(source, UriKind.Absolute, out var sourceUri))
            {
                return string.IsNullOrWhiteSpace(source) ? "sin origen" : "origen invalido";
            }

            return $"{sourceUri.Scheme}://{sourceUri.Host}";
        }

        private static bool TryValidateBridgeMessage(JObject msg, out string action, out string error)
        {
            action = string.Empty;
            error = string.Empty;

            var actionToken = msg["action"];
            if (!HasRequiredString(actionToken))
            {
                error = "Falta el campo action.";
                return false;
            }

            action = actionToken!.ToString();
            if (!KnownBridgeActions.Contains(action))
            {
                error = $"Action no registrada: {action}";
                return false;
            }

            if (RequiredBridgeStringFields.TryGetValue(action, out var requiredStrings))
            {
                foreach (var field in requiredStrings)
                {
                    if (!HasRequiredString(msg[field]))
                    {
                        error = $"Action {action} requiere el campo string {field}.";
                        return false;
                    }
                }
            }

            if (RequiredBridgeObjectFields.TryGetValue(action, out var requiredObjects))
            {
                foreach (var field in requiredObjects)
                {
                    if (msg[field]?.Type != JTokenType.Object)
                    {
                        error = $"Action {action} requiere el objeto {field}.";
                        return false;
                    }
                }
            }

            if (OptionalBridgeBooleanFields.TryGetValue(action, out var optionalBooleans))
            {
                foreach (var field in optionalBooleans)
                {
                    var token = msg[field];
                    if (token != null && token.Type != JTokenType.Boolean)
                    {
                        error = $"Action {action} recibio un boolean invalido en {field}.";
                        return false;
                    }
                }
            }

            if (OptionalBridgeIntegerFields.TryGetValue(action, out var optionalIntegers))
            {
                foreach (var field in optionalIntegers)
                {
                    var token = msg[field];
                    if (token != null && token.Type != JTokenType.Integer)
                    {
                        error = $"Action {action} recibio un entero invalido en {field}.";
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool HasRequiredString(JToken? token)
        {
            return token?.Type == JTokenType.String && !string.IsNullOrWhiteSpace(token.ToString());
        }

        private async void WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            var actionForLog = string.Empty;

            try
            {
                if (!IsTrustedWebMessageSource(args.Source))
                {
                    _launcherLogService.Log(
                        WebViewBridgeLogSource,
                        $"Mensaje rechazado por origen no confiable: {FormatBridgeSourceForLog(args.Source)}.");
                    return;
                }

                var msgText = args.TryGetWebMessageAsString();
                var msg = JObject.Parse(msgText);
                if (!TryValidateBridgeMessage(msg, out var action, out var validationError))
                {
                    _launcherLogService.Log(WebViewBridgeLogSource, $"Mensaje rechazado: {validationError}");
                    ShowToast("Solicitud de la interfaz ignorada por validacion.");
                    return;
                }

                actionForLog = action;
                await ProcessWebMessageInternalAsync(action, msg);
            }
            catch (JsonException ex)
            {
                _launcherLogService.Log(WebViewBridgeLogSource, $"JSON invalido recibido desde la interfaz: {ex.Message}");
                ShowToast("La interfaz envio una solicitud invalida.");
            }
            catch (Exception ex)
            {
                var actionLabel = string.IsNullOrWhiteSpace(actionForLog) ? "desconocida" : actionForLog;
                _launcherLogService.Log(WebViewBridgeLogSource, $"Error procesando accion {actionLabel}: {ex}");
                ShowLaunchFailure("No se pudo procesar la solicitud de la interfaz. Revisa el registro para mas detalle.");
            }
        }

        public async Task ProcessWebMessageInternalAsync(string action, JObject msg)
        {
            switch (action)
            {
                    case "minimizeWindow":
                        WindowState = WindowState.Minimized;
                        break;

                    case "toggleMaximizeWindow":
                        ToggleMaximizeState();
                        break;

                    case "closeWindow":
                        Close();
                        break;

                    case "startDrag":
                        StartWindowDrag();
                        break;

                    // Acciones de cuentas locales de Steam.
                    case "switch":
                        await _accountWebHandler.HandleAccountSwitchAsync(
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["accountName"]?.ToString() ?? string.Empty,
                            msg["offline"]?.ToObject<bool>() ?? false,
                            msg["personaState"]?.ToObject<int?>() ?? -1);
                        break;

                    case "repairAccount":
                        await _accountWebHandler.HandleAccountRepairAsync(
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["accountName"]?.ToString() ?? string.Empty,
                            ParseRepairLevel(msg["level"]?.ToString()));
                        break;

                    case "deleteAccount":
                        await _accountWebHandler.HandleAccountDeleteAsync(
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["accountName"]?.ToString() ?? string.Empty);
                        break;

                    case "createAccountShortcut":
                        HandleAccountShortcutCreation(
                            msg["accountLabel"]?.ToString() ?? string.Empty,
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["accountName"]?.ToString() ?? string.Empty,
                            msg["personaState"]?.ToObject<int?>() ?? -1);
                        break;

                    case "clearLauncherCache":
                        HandleLauncherCacheResetRequest();
                        break;

                    case "browseGameSavePath":
                        {
                            var appId = msg["appId"]?.ToString() ?? string.Empty;
                            using var dialog = new WinForms.FolderBrowserDialog
                            {
                                Description = "Seleccionar carpeta de archivos de guardado para el juego",
                                ShowNewFolderButton = true
                            };
                            var win32Window = new WindowWrapper(new System.Windows.Interop.WindowInteropHelper(this).Handle);
                            if (dialog.ShowDialog(win32Window) == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
                            {
                                var settings = _launcherSettingsService.Load();
                                settings.GameSavePaths[appId] = dialog.SelectedPath;
                                _launcherSettings = _launcherSettingsService.Save(settings);
                                await SendGamesToWebAsync();
                                PostMessageToWeb(new
                                {
                                    type = "gameSavePathUpdated",
                                    appId = appId,
                                    savePath = dialog.SelectedPath
                                });
                                ShowToast("Ruta de guardado actualizada.");
                            }
                        }
                        break;

                    case "updateGameSavePath":
                        {
                            var appId = msg["appId"]?.ToString() ?? string.Empty;
                            var savePath = msg["savePath"]?.ToString() ?? string.Empty;
                            var settings = _launcherSettingsService.Load();
                            settings.GameSavePaths[appId] = savePath;
                            _launcherSettings = _launcherSettingsService.Save(settings);
                            await SendGamesToWebAsync();
                        }
                        break;

                    case "browseGlobalBackupDestination":
                        {
                            using var dialog = new WinForms.FolderBrowserDialog
                            {
                                Description = "Seleccionar carpeta destino global para copias de seguridad",
                                ShowNewFolderButton = true
                            };
                            var win32Window = new WindowWrapper(new System.Windows.Interop.WindowInteropHelper(this).Handle);
                            if (dialog.ShowDialog(win32Window) == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
                            {
                                var settings = _launcherSettingsService.Load();
                                settings.GlobalBackupDestination = dialog.SelectedPath;
                                _launcherSettings = _launcherSettingsService.Save(settings);
                                SendSettingsToWeb();
                                ShowToast("Carpeta de copias de seguridad configurada.");
                            }
                        }
                        break;

                    case "updateGlobalBackupDestination":
                        {
                            var destinationPath = msg["destinationPath"]?.ToString() ?? string.Empty;
                            var settings = _launcherSettingsService.Load();
                            settings.GlobalBackupDestination = destinationPath;
                            _launcherSettings = _launcherSettingsService.Save(settings);
                            SendSettingsToWeb();
                        }
                        break;

                    case "reportDenuvoCooldown":
                        {
                            var appId = msg["appId"]?.ToString() ?? string.Empty;
                            var steamId = msg["steamId"]?.ToString() ?? string.Empty;
                            if (!string.IsNullOrEmpty(appId) && !string.IsNullOrEmpty(steamId))
                            {
                                var settings = _launcherSettingsService.Load();
                                var key = $"{steamId}_{appId}";
                                settings.DenuvoCooldowns[key] = DateTime.Now.AddHours(24);
                                _launcherSettings = _launcherSettingsService.Save(settings);
                                SendSettingsToWeb();
                                ShowToast("Bloqueo Denuvo registrado por 24 horas.");
                            }
                        }
                        break;

                    case "clearDenuvoCooldown":
                        {
                            var appId = msg["appId"]?.ToString() ?? string.Empty;
                            var steamId = msg["steamId"]?.ToString() ?? string.Empty;
                            if (!string.IsNullOrEmpty(appId) && !string.IsNullOrEmpty(steamId))
                            {
                                var settings = _launcherSettingsService.Load();
                                var key = $"{steamId}_{appId}";
                                if (settings.DenuvoCooldowns.Remove(key))
                                {
                                    _launcherSettings = _launcherSettingsService.Save(settings);
                                    SendSettingsToWeb();
                                    ShowToast("Bloqueo de Denuvo restablecido.");
                                }
                            }
                        }
                        break;

                    // Acciones del catalogo de juegos y lanzamientos.
                    case "getGames":
                        await SendGamesToWebAsync(); // Keep this one for now to avoid cross-coupling _gameScanTask
                        break;

                    case "launchGame":
                        await _gameLaunchFlowService.LaunchGameAsync(new LaunchRequest
                        {
                            AppId = msg["appId"]?.ToString() ?? string.Empty,
                            Offline = msg["offline"]?.ToObject<bool>() ?? false,
                            PersonaState = msg["personaState"]?.ToObject<int?>() ?? -1,
                            PreferredSteamId = msg["steamId"]?.ToString() ?? string.Empty,
                            PreferredAccountName = msg["accountName"]?.ToString() ?? string.Empty,
                            UseAssociatedAccount = true,
                            Source = "ui"
                        });
                        break;

                    case "activateDenuvoGame":
                        await _gameLaunchFlowService.ActivateDenuvoGameAsync(new LaunchRequest
                        {
                            AppId = msg["appId"]?.ToString() ?? string.Empty,
                            Offline = false,
                            PersonaState = 1,
                            PreferredSteamId = msg["steamId"]?.ToString() ?? string.Empty,
                            PreferredAccountName = msg["accountName"]?.ToString() ?? string.Empty,
                            UseAssociatedAccount = true,
                            ActivateDenuvo = true,
                            Source = "ui"
                        });
                        break;

                    case "openFolder":
                        _gameWebHandler.OpenFolder(msg["path"]?.ToString() ?? string.Empty);
                        break;

                    case "createShortcut":
                        _gameWebHandler.CreateShortcut(
                            msg["name"]?.ToString() ?? string.Empty,
                            msg["appId"]?.ToString() ?? string.Empty,
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["accountLabel"]?.ToString() ?? string.Empty,
                            msg["iconPath"]?.ToString() ?? string.Empty);
                        break;

                    case "openInSteam":
                        _gameWebHandler.OpenInSteam(msg["appId"]?.ToString() ?? string.Empty);
                        break;

                    case "openSteamAccountLogin":
                        await HandleOpenSteamAccountLoginAsync(); // Local to main window
                        break;

                    case "uninstallGame":
                        _gameWebHandler.UninstallGame(
                            msg["appId"]?.ToString() ?? string.Empty,
                            msg["gameName"]?.ToString() ?? string.Empty);
                        break;

                    case "copyClipboard":
                        WpfClipboard.SetText(msg["text"]?.ToString() ?? string.Empty);
                        break;

                    case "openWebsite":
                        HandleOpenWebsite(msg["url"]?.ToString() ?? string.Empty);
                        break;

                    // Acciones de asociaciones manuales y configuracion general.
                    case "assignAccount":
                        await _gameLaunchFlowService.AssignAccountAndResumeAsync(
                            msg["appId"]?.ToString() ?? string.Empty,
                            msg["steamId"]?.ToString() ?? string.Empty);
                        break;

                    case "clearAccount":
                        await _gameLaunchFlowService.ClearAccountAsync(msg["appId"]?.ToString() ?? string.Empty);
                        break;

                    case "saveSettings":
                        HandleSaveSettings(msg["settings"]?.ToObject<LauncherSettingsModel>() ?? new LauncherSettingsModel());
                        break;

                    case "switchEpicAccount":
                        await _epicEaWebHandler.HandleEpicAccountSwitchAsync(
                            msg["accountId"]?.ToString() ?? string.Empty,
                            msg["accountName"]?.ToString() ?? string.Empty,
                            msg["offline"]?.ToObject<bool>() ?? false);
                        break;

                    case "switchEaAccount":
                        await _epicEaWebHandler.HandleEaAccountSwitchAsync(
                            msg["accountId"]?.ToString() ?? string.Empty,
                            msg["accountName"]?.ToString() ?? string.Empty,
                            msg["offline"]?.ToObject<bool>() ?? false);
                        break;

                    case "getEpicAccounts":
                        _epicEaWebHandler.SendEpicAccountsToWeb();
                        break;

                    case "getEaAccounts":
                        _epicEaWebHandler.SendEaAccountsToWeb();
                        break;

                    case "openEpicAccountLogin":
                        _epicEaWebHandler.HandleOpenEpicAccountLogin();
                        break;

                    case "openEaAccountLogin":
                        _epicEaWebHandler.HandleOpenEaAccountLogin();
                        break;

                    case "browseEpicPath":
                        HandleBrowseEpicPath();
                        break;

                    case "browseEaPath":
                        HandleBrowseEaPath();
                        break;

                    case "deleteEpicAccount":
                        _epicEaWebHandler.HandleDeleteEpicAccount(msg["accountId"]?.ToString() ?? string.Empty);
                        break;

                    case "deleteEaAccount":
                        _epicEaWebHandler.HandleDeleteEaAccount(msg["accountId"]?.ToString() ?? string.Empty);
                        break;

                    // Acciones del modulo Ubisoft Offline.
                    case "getUbisoftOfflineState":
                        _solutionWebHandler.SendUbisoftOfflineToWeb();
                        break;

                    case "activateUbisoftOffline":
                        await _solutionWebHandler.ActivateUbisoftOffline();
                        break;

                    case "restoreUbisoftConnection":
                        await _solutionWebHandler.RestoreUbisoftConnection();
                        break;

                    case "saveUbisoftOfflineConfig":
                        await _solutionWebHandler.SaveUbisoftOfflineConfig(msg["config"]?.ToObject<UbisoftOfflineConfigModel>() ?? new UbisoftOfflineConfigModel());
                        break;

                    case "resetUbisoftOfflineConfig":
                        await _solutionWebHandler.ResetUbisoftOfflineConfig();
                        break;

                    case "runUbisoftOfflineDiagnostics":
                        await _solutionWebHandler.RunUbisoftOfflineDiagnostics();
                        break;

                    case "testUbisoftOfflineDetection":
                        await _solutionWebHandler.TestUbisoftOfflineDetection();
                        break;

                    // Acciones de snapshots, deteccion y aplicacion de soluciones AC1/RD2.
                    case "getAc1PatchState":
                        _solutionWebHandler.SendAc1PatchToWeb();
                        break;

                    case "getRd2SolutionState":
                        _solutionWebHandler.SendRd2SolutionToWeb();
                        break;

                    case "getDownloadableFixesState":
                        _solutionWebHandler.SendDownloadableFixesToWeb();
                        break;

                    case "detectRd2SolutionGameDir":
                        await HandleDetectRd2SolutionGameDirAsync(); // Uses local method for TryResolve
                        break;

                    case "browseRd2SolutionGameDir":
                        await HandleBrowseRd2SolutionGameDirAsync();
                        break;

                    case "applyRd2Solution":
                        await HandleApplyRd2SolutionAsync();
                        break;

                    case "saveRd2SolutionConfig":
                        await _solutionWebHandler.SaveRd2SolutionConfig(msg["config"]?.ToObject<Rd2SolutionConfigModel>() ?? new Rd2SolutionConfigModel());
                        break;

                    case "resetRd2SolutionConfig":
                        await _solutionWebHandler.ResetRd2SolutionConfig();
                        break;

                    case "refreshDownloadableFixesCatalog":
                        await _solutionWebHandler.RefreshDownloadableFixesCatalog();
                        break;

                    case "saveDownloadableFixesConfig":
                        await _solutionWebHandler.SaveDownloadableFixesConfig(msg["config"]?.ToObject<DownloadableFixesConfigModel>() ?? new DownloadableFixesConfigModel());
                        break;

                    case "resetDownloadableFixesConfig":
                        await _solutionWebHandler.ResetDownloadableFixesConfig();
                        break;

                    case "saveDownloadableFixGameDir":
                        await _solutionWebHandler.SaveDownloadableFixGameDir(
                            msg["fixId"]?.ToString() ?? string.Empty,
                            msg["gameDir"]?.ToString() ?? string.Empty);
                        break;

                    case "clearDownloadableFixGameDir":
                        await _solutionWebHandler.ClearDownloadableFixGameDir(msg["fixId"]?.ToString() ?? string.Empty);
                        break;

                    case "browseDownloadableFixGameDir":
                        await HandleBrowseDownloadableFixGameDirAsync(msg["fixId"]?.ToString() ?? string.Empty);
                        break;

                    case "applyDownloadableFix":
                        await _solutionWebHandler.ApplyDownloadableFix(msg["fixId"]?.ToString() ?? string.Empty);
                        break;

                    case "applyAc1Patch":
                        await _solutionWebHandler.ApplyAc1Patch();
                        break;

                    case "undoAc1Patch":
                        await _solutionWebHandler.UndoAc1Patch();
                        break;

                    case "runAc1PatchDiagnostics":
                        await _solutionWebHandler.RunAc1PatchDiagnostics();
                        break;

                    case "saveAc1PatchConfig":
                        await _solutionWebHandler.SaveAc1PatchConfig(msg["config"]?.ToObject<Ac1PatchConfigModel>() ?? new Ac1PatchConfigModel());
                        break;

                    case "resetAc1PatchConfig":
                        await _solutionWebHandler.ResetAc1PatchConfig();
                        break;

                    case "getVdfBackups":
                        await HandleGetVdfBackupsAsync();
                        break;

                    case "restoreVdfBackup":
                        await HandleRestoreVdfBackupAsync(msg["timestamp"]?.ToString() ?? string.Empty);
                        break;

                    case "getBackupSyncConfig":
                        await HandleGetBackupSyncConfigAsync();
                        break;

                    case "saveBackupSyncConfig":
                        await HandleSaveBackupSyncConfigAsync(msg["config"]?.ToObject<JObject>() ?? new JObject());
                        break;

                    case "testSyncConnection":
                        await HandleTestSyncConnectionAsync();
                        break;

                    case "browseBackupSyncLocalPath":
                        await HandleBrowseBackupSyncLocalPathAsync();
                        break;

                    case "startBackupSyncOAuth":
                        await HandleStartBackupSyncOAuthAsync();
                        break;

                    case "checkForUpdates":
                        await CheckForUpdatesAsync(showCurrentMessage: true, promptToInstall: true);
                        break;

                    // Acciones de respaldo, restauracion y copia de userdata por cuenta.
                    case "backupGameUserData":
                        await _gameLaunchFlowService.BackupGameUserDataAsync(
                            msg["appId"]?.ToString() ?? string.Empty,
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["gameName"]?.ToString() ?? string.Empty);
                        break;

                    case "restoreGameUserData":
                        await _gameLaunchFlowService.RestoreGameUserDataAsync(
                            msg["appId"]?.ToString() ?? string.Empty,
                            msg["steamId"]?.ToString() ?? string.Empty,
                            msg["gameName"]?.ToString() ?? string.Empty);
                        break;

                    case "copyGameUserData":
                        await _gameLaunchFlowService.CopyGameUserDataAsync(
                            msg["appId"]?.ToString() ?? string.Empty,
                            msg["sourceSteamId"]?.ToString() ?? string.Empty,
                            msg["targetSteamId"]?.ToString() ?? string.Empty,
                            msg["gameName"]?.ToString() ?? string.Empty);
                        break;

                    default:
                        _launcherLogService.Log(WebViewBridgeLogSource, $"Accion desconocida ignorada: {action}");
                        break;
                }
        }

        private async Task HandleOpenSteamAccountLoginAsync()
        {
            var workflowCancellation = await AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operacion de Steam en curso. Espera a que termine antes de agregar una cuenta.");
            if (workflowCancellation == null)
            {
                ShowToast("Ya hay una operacion de Steam en curso. Espera a que termine antes de agregar una cuenta.");
                return;
            }

            if (string.IsNullOrWhiteSpace(SteamPath))
            {
                ReleaseCancellableSteamWorkflow(workflowCancellation);
                ShowLaunchFailure("No se pudo localizar Steam en este equipo.");
                return;
            }

            try
            {
                var result = await _offlineLaunchService.OpenManualLoginAsync(SteamPath, workflowCancellation.Token);
                PersistLogs("manual-login", result.Logs);

                if (result.Cancelled)
                {
                    return;
                }

                if (!result.Success)
                {
                    ShowLaunchFailure(result.Message);
                    return;
                }

                ScheduleSteamAccountRefresh(delayMilliseconds: 1500);
                ShowToast(result.Message);
            }
            finally
            {
                ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        private void HandleOpenWebsite(string url)
        {
            if (_gameActionService.OpenExternalUrl(url))
            {
                return;
            }

            ShowLaunchFailure("No se pudo abrir la pagina web oficial en el navegador predeterminado.");
        }

        private Task<GameDetectionResult> GetOrCreateGameScanTask()
        {
            lock (_gameScanLock)
            {
                if (_gameScanTask == null || _gameScanTask.IsCompleted)
                {
                    var steamPath = SteamPath ?? string.Empty;
                    _gameScanTask = Task.Run(() => _gameService.GetInstalledGames(steamPath));
                }

                return _gameScanTask;
            }
        }

        public async Task SendGamesToWebAsync()
        {
            Task<GameDetectionResult>? scanTask = null;

            try
            {
                scanTask = GetOrCreateGameScanTask();
                var result = await scanTask;

                _launcherLogService?.LogRange("game-scan", result.Logs);

                var settings = _launcherSettingsService.Load();
                var steamPath = SteamPath ?? string.Empty;
                foreach (var game in result.Games)
                {
                    if (settings.GameSavePaths != null && settings.GameSavePaths.TryGetValue(game.AppId, out var customPath) && !string.IsNullOrEmpty(customPath))
                    {
                        game.SavePath = customPath;
                    }
                    else
                    {
                        game.SavePath = _gameSaveBackupService.ResolveSavePath(game.AppId, game.Name, steamPath, game.AssociatedSteamId);
                    }
                }

                PostMessageToWeb(new
                {
                    type = "games",
                    data = result
                });
            }
            catch (Exception ex)
            {
                WpfMessageBox.Show("Error al leer los juegos: " + ex.Message);
            }
            finally
            {
                if (scanTask != null)
                {
                    lock (_gameScanLock)
                    {
                        if (ReferenceEquals(_gameScanTask, scanTask) && scanTask.IsCompleted)
                        {
                            _gameScanTask = null;
                        }
                    }
                }
            }
        }

        private async Task HandleDetectRd2SolutionGameDirAsync()
        {
            var detectedPath = await TryResolveRd2GameDirectoryAsync();
            if (string.IsNullOrWhiteSpace(detectedPath))
            {
                ShowLaunchFailure("No se pudo detectar la carpeta de Red Dead Redemption 2. Selecciona la ruta manualmente.");
                return;
            }

            var createBackup = _rd2SolutionService.GetSnapshot().Config.CreateBackup;
            if (!await SaveSelectedRd2GameDirectoryAsync(detectedPath, createBackup))
            {
                return;
            }

            ShowToast($"Carpeta de RD2 detectada: {detectedPath}");
        }

        private async Task HandleBrowseRd2SolutionGameDirAsync()
        {
            var snapshot = _rd2SolutionService.GetSnapshot();
            var selectedPath = await PromptForRd2InstallDirectoryAsync(snapshot.Config.GameDir);
            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return;
            }

            await SaveSelectedRd2GameDirectoryAsync(selectedPath, snapshot.Config.CreateBackup);
        }

        private async Task HandleApplyRd2SolutionAsync()
        {
            var rd2Snapshot = _rd2SolutionService.GetSnapshot();
            var downloadableSnapshot = _downloadableFixesCatalogService.GetSnapshot();
            var remoteFix = FindRd2DownloadableFix(downloadableSnapshot);
            DownloadableFixesCommandResult? refreshResult = null;

            if (remoteFix == null && !string.IsNullOrWhiteSpace(downloadableSnapshot.Config.CatalogUrl))
            {
                refreshResult = await RunDownloadableFixesCommandAsync(
                    () => _downloadableFixesCatalogService.RefreshCatalog(),
                    "No se pudo sincronizar el catalogo remoto de RD2");

                if (refreshResult != null && !refreshResult.IsError)
                {
                    downloadableSnapshot = _downloadableFixesCatalogService.GetSnapshot();
                    remoteFix = FindRd2DownloadableFix(downloadableSnapshot);
                }
            }

            var hasBundledPackage = rd2Snapshot.PackagedFilesCount > 0;
            if (remoteFix == null && !hasBundledPackage)
            {
                if (refreshResult != null && refreshResult.IsError)
                {
                    ShowLaunchFailure(refreshResult.Message);
                    return;
                }

                ShowLaunchFailure("No hay un fix remoto de RD2 en el catalogo actual ni un paquete local integrado en el launcher.");
                return;
            }

            var selectedGameDir = await PromptForRd2InstallDirectoryAsync(remoteFix?.ResolvedGameDir ?? rd2Snapshot.Config.GameDir);
            if (string.IsNullOrWhiteSpace(selectedGameDir))
            {
                return;
            }

            if (!await SaveSelectedRd2GameDirectoryAsync(selectedGameDir, rd2Snapshot.Config.CreateBackup))
            {
                return;
            }

            if (remoteFix != null)
            {
                ShowToast("Descargando el fix de RD2 y aplicandolo sobre la carpeta seleccionada...");

                var applyResult = await RunDownloadableFixesCommandAsync(
                    () => _downloadableFixesCatalogService.ApplyFix(remoteFix.Id),
                    "No se pudo aplicar el fix remoto de RD2");

                if (applyResult == null)
                {
                    return;
                }

                if (applyResult.IsError)
                {
                    ShowLaunchFailure(applyResult.Message);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(applyResult.Message))
                {
                    ShowToast(applyResult.Message);
                }

                return;
            }

            ShowToast("Aplicando el paquete integrado de RD2 sobre la carpeta seleccionada...");
            await ExecuteRd2SolutionActionAsync(() => _rd2SolutionService.ApplyFiles(selectedGameDir));
        }

        private async Task HandleBrowseDownloadableFixGameDirAsync(string fixId)
        {
            if (string.IsNullOrWhiteSpace(fixId))
            {
                ShowLaunchFailure("No se recibio el identificador del fix descargable.");
                return;
            }

            var snapshot = _downloadableFixesCatalogService.GetSnapshot();
            var fix = snapshot.Fixes.FirstOrDefault(item => string.Equals(item.Id, fixId, StringComparison.OrdinalIgnoreCase));
            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = $"Selecciona la carpeta del juego para {fix?.Title ?? fixId}",
                ShowNewFolderButton = false,
                SelectedPath = fix != null && Directory.Exists(fix.ResolvedGameDir) ? fix.ResolvedGameDir : string.Empty
            };

            var win32Window = new WindowWrapper(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            if (dialog.ShowDialog(win32Window) != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                return;
            }

            await _solutionWebHandler.SaveDownloadableFixGameDir(fixId, dialog.SelectedPath);
        }

        private static DownloadableFixListItemModel? FindRd2DownloadableFix(DownloadableFixesSnapshotModel? snapshot)
        {
            if (snapshot == null)
            {
                return null;
            }

            var exactMatch = snapshot.Fixes.FirstOrDefault(item =>
                string.Equals(item.Id, Rd2DownloadableFixId, StringComparison.OrdinalIgnoreCase));
            if (exactMatch != null)
            {
                return exactMatch;
            }

            return snapshot.Fixes.FirstOrDefault(item =>
                string.Equals(item.SteamAppId, Rd2SteamAppId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.GameName, "Red Dead Redemption 2", StringComparison.OrdinalIgnoreCase));
        }

        private static string? FirstExistingDirectory(params string?[] candidates)
        {
            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private async Task<string?> PromptForRd2InstallDirectoryAsync(string? preferredPath = null)
        {
            var rd2Snapshot = _rd2SolutionService.GetSnapshot();
            var remoteFix = FindRd2DownloadableFix(_downloadableFixesCatalogService.GetSnapshot());
            var selectedPath = FirstExistingDirectory(
                preferredPath,
                remoteFix?.ResolvedGameDir,
                rd2Snapshot.Config.GameDir,
                rd2Snapshot.ResolvedGameDir);

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                selectedPath = await TryResolveRd2GameDirectoryAsync();
            }

            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = "Selecciona la carpeta de instalacion de Red Dead Redemption 2",
                ShowNewFolderButton = false,
                SelectedPath = selectedPath ?? string.Empty
            };

            var win32Window = new WindowWrapper(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            if (dialog.ShowDialog(win32Window) != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                return null;
            }

            return dialog.SelectedPath;
        }

        private async Task<bool> SaveSelectedRd2GameDirectoryAsync(string selectedGameDir, bool createBackup)
        {
            var rd2Config = _rd2SolutionService.GetSnapshot().Config;
            rd2Config.GameDir = selectedGameDir;
            rd2Config.CreateBackup = createBackup;

            var saveRd2Result = await RunRd2SolutionCommandAsync(
                () => _rd2SolutionService.SaveConfiguration(rd2Config),
                "No se pudo guardar la carpeta seleccionada de RD2");
            if (saveRd2Result == null)
            {
                return false;
            }

            if (saveRd2Result.IsError)
            {
                ShowLaunchFailure(saveRd2Result.Message);
                return false;
            }

            var saveRemoteResult = await RunDownloadableFixesCommandAsync(
                () => _downloadableFixesCatalogService.SaveManualGameDirectory(Rd2DownloadableFixId, selectedGameDir),
                "No se pudo guardar la carpeta remota de RD2");
            if (saveRemoteResult == null)
            {
                return false;
            }

            if (saveRemoteResult.IsError)
            {
                ShowLaunchFailure(saveRemoteResult.Message);
                return false;
            }

            return true;
        }

        private async Task ProcessStartupLaunchRequestAsync()
        {
            if (_startupLaunchRequest == null)
            {
                return;
            }

            var startupRequest = _startupLaunchRequest;
            _startupLaunchRequest = null;

            if (startupRequest.SwitchOnly && string.IsNullOrWhiteSpace(startupRequest.AppId))
            {
                await HandleAccountSwitchAsync(
                    startupRequest.PreferredSteamId,
                    startupRequest.PreferredAccountName,
                    startupRequest.Offline,
                    startupRequest.PersonaState);
                return;
            }

            await _gameLaunchFlowService.LaunchGameAsync(startupRequest);
        }

        private async Task HandleAccountSwitchAsync(string steamId, string accountName, bool offline, int personaState = -1)
        {
            var workflowCancellation = await AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operación de Steam en curso. Espera a que termine antes de cambiar de cuenta.");
            if (workflowCancellation == null)
            {
                ShowToast("Ya hay una operación de Steam en curso. Espera a que termine antes de cambiar de cuenta.");
                return;
            }

            try
            {
                var account = ResolveAccountOrShowFailure(steamId, accountName);
                if (account == null)
                {
                    return;
                }

                var result = await _offlineLaunchService.SwitchAccountAndLaunchAsync(
                    SteamPath!,
                    account,
                    string.Empty,
                    account.Name,
                    offline,
                    personaState,
                    workflowCancellation.Token);

                if (result.Cancelled)
                {
                    PersistLogs("account-switch", result.Logs);
                    return;
                }

                PersistLogs("account-switch", result.Logs);
                if (!result.Success)
                {
                    ShowLaunchFailure(result.Message);
                    return;
                }

                ShowToast(result.Message);
                SendAccountsToWeb();
            }
            finally
            {
                ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        private async Task HandleAccountRepairAsync(string steamId, string accountName, RepairLevel repairLevel)
        {
            var workflowCancellation = await AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operación de Steam en curso. Espera a que termine antes de iniciar otro juego.");
            if (workflowCancellation == null)
            {
                ShowToast("Ya hay una operación de Steam en curso. Espera a que termine antes de reparar otra cuenta.");
                return;
            }

            try
            {
                var account = ResolveAccountOrShowFailure(steamId, accountName);
                if (account == null)
                {
                    return;
                }

                var result = await _offlineLaunchService.RepairOfflineAccountStateAsync(SteamPath!, account, repairLevel, workflowCancellation.Token);
                if (result.Cancelled)
                {
                    PersistLogs("account-repair", result.Logs);
                    return;
                }

                PersistLogs("account-repair", result.Logs);
                if (!result.Success)
                {
                    ShowLaunchFailure(result.Message);
                    return;
                }

                ShowToast(result.Message);
                SendAccountsToWeb();
            }
            finally
            {
                ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        private async Task HandleAccountDeleteAsync(string steamId, string accountName)
        {
            var workflowCancellation = await AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operación de Steam en curso. Espera a que termine antes de iniciar otro juego.");
            if (workflowCancellation == null)
            {
                ShowToast("Ya hay una operacion de Steam en curso. Espera a que termine antes de eliminar una cuenta.");
                return;
            }

            var logs = new System.Collections.Generic.List<string>();
            void Log(string message) => logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (string.IsNullOrWhiteSpace(SteamPath))
                {
                    ShowLaunchFailure("No se pudo localizar Steam en este equipo.");
                    return;
                }

                if (IsSteamRunning())
                {
                    var message = "Cierra Steam por completo antes de eliminar una cuenta local.";
                    Log(message);
                    PersistLogs("account-delete", logs);
                    ShowLaunchFailure(message);
                    return;
                }

                var account = ResolveAccountOrShowFailure(steamId, accountName);
                if (account == null)
                {
                    return;
                }

                Log($"Deleting local Steam account {account.SteamId}.");
                if (!_loginUsersStore.TryRemoveUser(SteamPath, account.SteamId, Log, out var removedUser))
                {
                    Log("The selected account could not be removed from loginusers.vdf.");
                    PersistLogs("account-delete", logs);
                    ShowLaunchFailure("No se pudo eliminar la cuenta local seleccionada.");
                    return;
                }

                var registryAccountName = string.IsNullOrWhiteSpace(removedUser?.AccountName)
                    ? account.AccountName
                    : removedUser!.AccountName;
                ClearRegistryForRemovedAccount(registryAccountName, Log);

                var clearedAssociations = _gameAccountResolver.ClearManualAssociationsForSteamId(account.SteamId);
                if (clearedAssociations > 0)
                {
                    Log($"Cleared {clearedAssociations} manual game associations tied to SteamID {account.SteamId}.");
                }

                _gameAccountResolver.RefreshCache(SteamPath);

                _gameLaunchFlowService.ClearPendingForSteamId(account.SteamId);

                PersistLogs("account-delete", logs);
                SendAccountsToWeb();
                await SendGamesToWebAsync();
                ShowToast($"Se elimino la cuenta local {BuildAccountLabel(account)}.");
            }
            finally
            {
                ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        private async Task HandleGameLaunchAsync(LaunchRequest request)
        {
            await _gameLaunchFlowService.LaunchGameAsync(request);
        }

        private async Task HandleDenuvoGameActivationAsync(LaunchRequest request)
        {
            await _gameLaunchFlowService.ActivateDenuvoGameAsync(request);
        }

        private async Task HandleAssignAccountAsync(string appId, string steamId)
        {
            await _gameLaunchFlowService.AssignAccountAndResumeAsync(appId, steamId);
        }

        private async Task HandleClearAccountAsync(string appId)
        {
            await _gameLaunchFlowService.ClearAccountAsync(appId);
        }

        private void HandleShortcutCreation(string gameName, string appId, string steamId, string accountLabel, string iconPath)
        {
            var result = _shortcutService.CreateOfflineLaunchShortcut(gameName, appId, steamId, accountLabel, iconPath);
            PersistLogs("shortcut", result.Logs);

            if (!result.Success)
            {
                ShowLaunchFailure(result.Message);
                return;
            }

            ShowToast(result.Message);
        }

        private void HandleAccountShortcutCreation(string accountLabel, string steamId, string accountName, int personaState)
        {
            var result = _shortcutService.CreateAccountSwitchShortcut(accountLabel, steamId, accountName, personaState);
            PersistLogs("account-shortcut", result.Logs);

            if (!result.Success)
            {
                ShowLaunchFailure(result.Message);
                return;
            }

            ShowToast(result.Message);
        }

        private void HandleGameUninstallRequest(string appId, string gameName)
        {
            if (_gameActionService.OpenSteamUninstall(appId))
            {
                return;
            }

            var label = string.IsNullOrWhiteSpace(gameName) ? "el juego seleccionado" : gameName.Trim();
            ShowLaunchFailure($"No se pudo abrir la desinstalacion de {label} en Steam.");
        }

        public void HandleLauncherCacheResetRequest()
        {
            try
            {
                Directory.CreateDirectory(LauncherPaths.DiagnosticsRoot);
                File.WriteAllText(LauncherPaths.WebViewResetFlagPath, DateTime.Now.ToString("O"));

                if (Directory.Exists(LauncherPaths.ArtworkCacheRoot))
                {
                    Directory.Delete(LauncherPaths.ArtworkCacheRoot, recursive: true);
                }

                Directory.CreateDirectory(LauncherPaths.ArtworkCacheRoot);
                _launcherLogService.Log("support", "The launcher cache reset was scheduled from the UI.");
                ShowToast("La caché de la app se limpiará al reiniciar el launcher.");
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"No se pudo programar la limpieza de caché: {ex.Message}");
            }
        }

        private void HandleSaveSettings(LauncherSettingsModel settings)
        {
            try
            {
                _launcherSettings = _launcherSettingsService.Save(settings);
                _trayManagerService.ApplySettings(_launcherSettings);
                _trayManagerService.UpdateAccounts(_cachedAccounts);
                SendSettingsToWeb();
                ShowToast("Configuracion actualizada.");
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"No se pudo guardar la configuracion: {ex.Message}");
            }
        }

        private void HandleBrowseEpicPath()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Ejecutable de Epic Games Launcher (EpicGamesLauncher.exe)|EpicGamesLauncher.exe|Todos los archivos (*.*)|*.*",
                Title = "Seleccionar ejecutable de Epic Games"
            };

            if (dialog.ShowDialog(this) == true)
            {
                _launcherSettings.EpicPath = dialog.FileName;
                _launcherSettings = _launcherSettingsService.Save(_launcherSettings);
                SendSettingsToWeb();
                ShowToast("Ruta de Epic Games actualizada.");
            }
        }

        private void HandleBrowseEaPath()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Ejecutable de EA App (EADesktop.exe)|EADesktop.exe|Todos los archivos (*.*)|*.*",
                Title = "Seleccionar ejecutable de EA App"
            };

            if (dialog.ShowDialog(this) == true)
            {
                _launcherSettings.EaPath = dialog.FileName;
                _launcherSettings = _launcherSettingsService.Save(_launcherSettings);
                SendSettingsToWeb();
                ShowToast("Ruta de EA App actualizada.");
            }
        }

        private async Task HandleGameUserDataBackupAsync(string appId, string steamId, string gameName)
        {
            await ExecuteUserDataOperationAsync(
                "userdata-backup",
                () => _gameUserDataService.BackupGameData(SteamPath ?? string.Empty, steamId, appId, gameName));
        }

        private async Task HandleGameUserDataRestoreAsync(string appId, string steamId, string gameName)
        {
            await ExecuteUserDataOperationAsync(
                "userdata-restore",
                () => _gameUserDataService.RestoreGameData(SteamPath ?? string.Empty, steamId, appId, gameName));
        }

        private async Task HandleGameUserDataCopyAsync(string appId, string sourceSteamId, string targetSteamId, string gameName)
        {
            await ExecuteUserDataOperationAsync(
                "userdata-copy",
                () => _gameUserDataService.CopyGameData(SteamPath ?? string.Empty, sourceSteamId, targetSteamId, appId, gameName));
        }

        public async Task ExecuteUserDataOperationAsync(string logSource, Func<GameUserDataOperationResult> operation)
        {
            if (!await _steamWorkflowLock.WaitAsync(0))
            {
                ShowToast("Ya hay una operacion de Steam en curso. Espera a que termine antes de tocar userdata.");
                return;
            }

            try
            {
                var result = operation();
                PersistLogs(logSource, result.Logs);
                if (!result.Success)
                {
                    ShowLaunchFailure(result.Message);
                    return;
                }

                ShowToast(result.Message);
            }
            finally
            {
                _steamWorkflowLock.Release();
            }
        }

        private Task HandleTrayAccountSwitchAsync(SteamAccountModel account, bool offline)
        {
            return HandleAccountSwitchAsync(
                account.SteamId,
                account.AccountName,
                offline,
                offline ? 0 : 1);
        }

        private static RepairLevel ParseRepairLevel(string? rawValue)
        {
            return rawValue?.Trim().ToLowerInvariant() switch
            {
                "intermediate" or "medio" or "media" or "intermedia" => RepairLevel.Intermediate,
                "deep" or "profundo" or "profunda" => RepairLevel.Deep,
                _ => RepairLevel.Basic
            };
        }

        private void PromptAccountSelection(string appId, string message)
        {
            ShowToast(message);
            PostMessageToWeb(new
            {
                type = "promptAccountSelection",
                appId,
                message
            });
        }

        public void ShowToast(string message)
        {
            PostMessageToWeb(new
            {
                type = "toast",
                message
            });

            if (!IsVisible && _trayManagerService.IsEnabled)
            {
                _trayManagerService.ShowNotification(message, WinForms.ToolTipIcon.Info);
            }
        }

        public void PostMessageToWeb(object payload)
        {
            if (!_domContentLoaded || webView.CoreWebView2 == null)
            {
                return;
            }

            webView.CoreWebView2.PostWebMessageAsString(JsonConvert.SerializeObject(payload));
        }

        public void PersistLogs(string source, System.Collections.Generic.IEnumerable<string> logs)
        {
            _launcherLogService.LogRange(source, logs);
        }

        public void ShowLaunchFailure(string message)
        {
            if (!IsVisible && _trayManagerService.IsEnabled)
            {
                ShowLauncherFromTray();
                _trayManagerService.ShowNotification(message, WinForms.ToolTipIcon.Warning);
            }

            var finalMessage = $"{message}{Environment.NewLine}{Environment.NewLine}Registro: {_launcherLogService.LogFilePath}";
            _launcherLogService.Log("ui", message);
            WpfMessageBox.Show(finalMessage, "OffgamerPC Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public SteamAccountModel? ResolveAccountOrShowFailure(string steamId, string accountName)
        {
            if (string.IsNullOrWhiteSpace(SteamPath))
            {
                ShowLaunchFailure("No se pudo localizar Steam en este equipo.");
                return null;
            }

            var account = _steamAccountService.GetAccountBySteamId(SteamPath, steamId);
            if (account == null)
            {
                ShowLaunchFailure("La cuenta de Steam seleccionada no está disponible localmente.");
                return null;
            }

            if (string.IsNullOrEmpty(account.AccountName) && !string.IsNullOrWhiteSpace(accountName))
            {
                account.AccountName = accountName;
            }

            return account;
        }

        public async Task<CancellationTokenSource?> AcquireCancellableSteamWorkflowAsync(string busyMessage)
        {
            if (await _steamWorkflowLock.WaitAsync(0))
            {
                return ResetSteamWorkflowCancellation();
            }

            var activeCancellation = _steamWorkflowCancellation;
            if (activeCancellation == null)
            {
                ShowToast(busyMessage);
                return null;
            }

            activeCancellation.Cancel();
            if (!await _steamWorkflowLock.WaitAsync(5000))
            {
                ShowToast("La operación anterior de Steam sigue cerrándose. Intenta otra vez en unos segundos.");
                return null;
            }

            return ResetSteamWorkflowCancellation();
        }

        private CancellationTokenSource ResetSteamWorkflowCancellation()
        {
            _steamWorkflowCancellation?.Dispose();
            _steamWorkflowCancellation = new CancellationTokenSource();
            return _steamWorkflowCancellation;
        }

        public void ReleaseCancellableSteamWorkflow(CancellationTokenSource? workflowCancellation)
        {
            if (ReferenceEquals(_steamWorkflowCancellation, workflowCancellation))
            {
                _steamWorkflowCancellation = null;
            }

            workflowCancellation?.Dispose();
            _steamWorkflowLock.Release();
        }

        private static string BuildAccountLabel(SteamAccountModel account)
        {
            if (!string.IsNullOrWhiteSpace(account.Name))
            {
                return account.Name;
            }

            if (!string.IsNullOrWhiteSpace(account.AccountName))
            {
                return account.AccountName;
            }

            return account.SteamId;
        }

        public bool IsSteamRunning()
        {
            return Process.GetProcessesByName("steam").Length > 0 ||
                Process.GetProcessesByName("steamwebhelper").Length > 0 ||
                Process.GetProcessesByName("GameOverlayUI").Length > 0;
        }

        public void ClearRegistryForRemovedAccount(string accountName, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(accountName))
            {
                log("The removed account did not expose an AccountName, so no registry cleanup was needed.");
                return;
            }

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", writable: true);
                if (key == null)
                {
                    log("The Steam registry key was not available for cleanup.");
                    return;
                }

                var autoLoginUser = key.GetValue("AutoLoginUser")?.ToString()?.Trim() ?? string.Empty;
                if (!string.Equals(autoLoginUser, accountName.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    log("AutoLoginUser did not point to the removed account, so no registry values were cleared.");
                    return;
                }

                key.DeleteValue("AutoLoginUser", throwOnMissingValue: false);
                key.DeleteValue("RememberPassword", throwOnMissingValue: false);
                log("Steam registry values were cleared for the removed account.");
            }
            catch (Exception ex)
            {
                log($"Steam registry cleanup failed after account removal: {ex.Message}");
            }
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

        private async Task<string?> TryResolveRd2GameDirectoryAsync()
        {
            var detectedGame = await FindInstalledGameAsync("1174180");
            if (detectedGame == null)
            {
                var detectionResult = await GetOrCreateGameScanTask();
                if (!detectionResult.Success)
                {
                    return null;
                }

                detectedGame = detectionResult.Games.FirstOrDefault(game =>
                    !string.IsNullOrWhiteSpace(game.Name) &&
                    game.Name.Contains("Red Dead Redemption 2", StringComparison.OrdinalIgnoreCase));
            }

            if (detectedGame == null)
            {
                return null;
            }

            var installPath = BuildInstallPath(detectedGame);
            return Directory.Exists(installPath) ? installPath : null;
        }

        private async Task<GameModel?> FindInstalledGameAsync(string appId)
        {
            if (string.IsNullOrWhiteSpace(appId))
            {
                return null;
            }

            var detectionResult = await GetOrCreateGameScanTask();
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

        private static HashSet<string> GetPreferredExecutableNames(string installPath, string gameName)
        {
            var executableNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var scanResult = new InstallFolderArtworkResolver().Scan(installPath, gameName, _ => { });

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

        private async Task<IReadOnlyList<TrackedGameProcess>> WaitForActivatedGameProcessesAsync(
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
                        log(
                            $"Detected helper process while waiting for the main executable: {DescribeProcesses(newProcesses)}.");
                    }
                }

                await Task.Delay(1000, cancellationToken);
            }

            log("Timed out while waiting for the game process to appear.");
            return Array.Empty<TrackedGameProcess>();
        }

        private async Task<bool> CloseActivatedGameProcessesAsync(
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

        /// <summary>
        /// Representa un proceso de juego observado durante tareas de diagnostico o reparacion.
        /// </summary>
        private sealed class TrackedGameProcess
        {
            /// <summary>
            /// Obtiene el identificador del proceso.
            /// </summary>
            public int Id { get; init; }

            /// <summary>
            /// Obtiene la ruta completa del ejecutable detectado.
            /// </summary>
            public string ExecutablePath { get; init; } = string.Empty;

            /// <summary>
            /// Obtiene el nombre del ejecutable sin necesidad de recalcularlo desde la ruta.
            /// </summary>
            public string ExecutableName { get; init; } = string.Empty;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        public void StartWindowDrag()
        {
            InvokeOnUIThread(() =>
            {
                try
                {
                    var helper = new System.Windows.Interop.WindowInteropHelper(this);
                    ReleaseCapture();
                    SendMessage(helper.Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
                }
                catch
                {
                    try
                    {
                        if (WindowState != WindowState.Maximized)
                        {
                            DragMove();
                        }
                    }
                    catch { }
                }
            });
        }

        private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ToggleMaximizeState();
                return;
            }

            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                StartWindowDrag();
            }
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            ToggleMaximizeState();
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowBorder == null || MaximizeGlyph == null)
            {
                return;
            }

            var isMaximized = WindowState == WindowState.Maximized;
            WindowBorder.CornerRadius = isMaximized ? new CornerRadius(0) : new CornerRadius(16);
            WindowBorder.BorderThickness = isMaximized ? new Thickness(0) : new Thickness(1);
            MaximizeGlyph.Text = isMaximized ? "\uE923" : "\uE922";
        }

        private void ToggleMaximizeState()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_trayStartupRequested && _launcherSettings.EnableTray && _launcherSettings.StartMinimizedToTray)
            {
                HideToTray(showNotification: false);
            }
        }

        private bool HandleUbisoftOfflineClosing()
        {
            var snapshot = _ubisoftOfflineService.GetSnapshot();
            if (!snapshot.OfflineActive)
            {
                return true;
            }

            if (snapshot.Config.AutoRestoreOnClose)
            {
                var result = _ubisoftOfflineService.RestoreConnection(silent: true);
                if (result.IsError)
                {
                    ShowLaunchFailure(result.Message);
                    return false;
                }

                return true;
            }

            var answer = WpfMessageBox.Show(
                "Hay una sesion activa de Ubisoft Offline. Quieres restaurar antes de salir?",
                "OffgamerPC Launcher",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (answer == MessageBoxResult.Cancel)
            {
                return false;
            }

            if (answer == MessageBoxResult.Yes)
            {
                var result = _ubisoftOfflineService.RestoreConnection(silent: true);
                if (result.IsError)
                {
                    ShowLaunchFailure(result.Message);
                    return false;
                }
            }

            return true;
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_isApplyingUpdate)
            {
                return;
            }

            if (!_allowWindowClose &&
                _launcherSettings.EnableTray &&
                _launcherSettings.CloseToTrayOnClose &&
                _trayManagerService.IsEnabled)
            {
                e.Cancel = true;
                HideToTray(showNotification: true);
                return;
            }

            if (!HandleUbisoftOfflineClosing())
            {
                e.Cancel = true;
            }
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            DisposeSteamAccountWatcher();
            _trayManagerService.Dispose();
            _ubisoftOfflineService.Dispose();
            _ac1PatchService.Dispose();
            _rd2SolutionService.Dispose();
        }

        private void HideToTray(bool showNotification)
        {
            ShowInTaskbar = false;
            Hide();

            if (showNotification)
            {
                _trayManagerService.ShowNotification("OffgamerPC Launcher sigue activo en la bandeja.", WinForms.ToolTipIcon.Info);
            }
        }

        public void ShowLauncherFromTray()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(ShowLauncherFromTray);
                return;
            }

            ApplyWindowIcon();
            ShowInTaskbar = true;
            Show();

            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        public void ShowInformationMessage(string message, string caption)
        {
            WpfMessageBox.Show(
                message,
                caption,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async Task CheckForUpdatesAsync(bool showCurrentMessage, bool promptToInstall)
        {
            if (!await _updateCheckLock.WaitAsync(0))
            {
                if (showCurrentMessage)
                {
                    ShowToast("Ya se esta comprobando si hay actualizaciones.");
                }

                return;
            }

            try
            {
                SendUpdateStatus("checking", "Buscando actualizaciones...");
                var update = await _launcherUpdateService.CheckForUpdatesAsync();

                if (!update.IsUpdateAvailable)
                {
                    SendUpdateStatus("current", "La aplicacion esta actualizada.");
                    if (showCurrentMessage)
                    {
                        ShowToast($"Ya tienes la ultima version ({FormatVersion(update.CurrentVersion)}).");
                    }

                    return;
                }

                var latestVersion = FormatVersion(update.LatestVersion);
                if (update.InstallerAsset == null)
                {
                    SendUpdateStatus(
                        "error",
                        $"La version {latestVersion} no contiene un instalador MSI.");
                    if (showCurrentMessage)
                    {
                        ShowLaunchFailure(
                            $"La version {latestVersion} existe, pero no contiene el instalador necesario.");
                    }

                    return;
                }

                SendUpdateStatus(
                    "available",
                    $"Version {latestVersion} disponible.",
                    latestVersion);

                if (!promptToInstall ||
                    (!showCurrentMessage &&
                     string.Equals(_lastPromptedUpdateVersion, latestVersion, StringComparison.Ordinal)))
                {
                    return;
                }

                _lastPromptedUpdateVersion = latestVersion;
                var answer = WpfMessageBox.Show(
                    $"Hay una nueva version disponible: {latestVersion}.{Environment.NewLine}{Environment.NewLine}" +
                    "Quieres descargarla e instalarla ahora? Tus ajustes y respaldos privados se conservaran.",
                    "Actualizacion disponible",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (answer != MessageBoxResult.Yes)
                {
                    return;
                }

                SendUpdateStatus("downloading", "Descargando actualizacion...", latestVersion, 0);
                var progress = new Progress<int>(percentage =>
                    SendUpdateStatus(
                        "downloading",
                        $"Descargando actualizacion... {percentage}%",
                        latestVersion,
                        percentage));
                var installerPath = await _launcherUpdateService.DownloadInstallerAsync(update, progress);

                SendUpdateStatus("ready", "Actualizacion verificada. Abriendo instalador...", latestVersion, 100);
                if (!HandleUbisoftOfflineClosing())
                {
                    SendUpdateStatus(
                        "available",
                        $"Version {latestVersion} disponible. Instalacion cancelada.",
                        latestVersion);
                    return;
                }

                if (!_launcherUpdateService.LaunchInstaller(installerPath))
                {
                    SendUpdateStatus(
                        "available",
                        $"Version {latestVersion} disponible. Instalacion cancelada.",
                        latestVersion);
                    ShowToast("La instalacion fue cancelada.");
                    return;
                }

                _isApplyingUpdate = true;
                _allowWindowClose = true;
                WpfApplication.Current.Shutdown();
            }
            catch (Exception ex)
            {
                _launcherLogService.Log("updater", $"No se pudo completar la comprobacion de actualizaciones: {ex}");
                SendUpdateStatus("error", "No se pudo comprobar la actualizacion.");
                if (showCurrentMessage)
                {
                    ShowLaunchFailure(
                        "No se pudo comprobar la actualizacion. Revisa tu conexion y vuelve a intentarlo.");
                }
            }
            finally
            {
                _updateCheckLock.Release();
            }
        }

        private void SendUpdateStatus(
            string status,
            string message,
            string? latestVersion = null,
            int? progress = null)
        {
            PostMessageToWeb(new
            {
                type = "updateStatus",
                data = new
                {
                    status,
                    message,
                    currentVersion = FormatVersion(_launcherUpdateService.CurrentVersion),
                    latestVersion,
                    progress,
                    repositoryUrl = _launcherUpdateService.RepositoryUrl
                }
            });
        }

        private static string FormatVersion(Version version)
        {
            return $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
        }

        private void ExitFromTray()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(ExitFromTray);
                return;
            }

            _allowWindowClose = true;
            Close();
            WpfApplication.Current.Shutdown();
        }

        private async Task HandleGetVdfBackupsAsync()
        {
            try
            {
                var backups = _vdfBackupService.GetBackups();
                PostMessageToWeb(new
                {
                    type = "vdfBackups",
                    data = backups
                });
            }
            catch (Exception ex)
            {
                _launcherLogService.Log(WebViewBridgeLogSource, $"Failed to get VDF backups: {ex.Message}");
                PostMessageToWeb(new
                {
                    type = "vdfBackups",
                    data = Array.Empty<object>()
                });
            }
            await Task.CompletedTask;
        }

        private async Task HandleRestoreVdfBackupAsync(string timestamp)
        {
            if (string.IsNullOrWhiteSpace(timestamp))
            {
                ShowLaunchFailure("Marca temporal de copia de seguridad no válida.");
                return;
            }

            if (string.IsNullOrWhiteSpace(SteamPath))
            {
                ShowLaunchFailure("No se pudo localizar la carpeta de Steam.");
                return;
            }

            if (IsSteamRunning())
            {
                ShowLaunchFailure("Cierra Steam por completo antes de restaurar una copia de seguridad.");
                return;
            }

            var confirmResult = WpfMessageBox.Show(
                "¿Estás seguro de que deseas restaurar esta copia de seguridad? Se sobrescribirá el estado actual de las cuentas y configuraciones en Steam.",
                "Restaurar Copia de Seguridad",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirmResult != MessageBoxResult.Yes)
            {
                return;
            }

            var workflowCancellation = await AcquireCancellableSteamWorkflowAsync(
                "Hay una operación de Steam en curso. Por favor, espera a que termine.");
            if (workflowCancellation == null)
            {
                return;
            }

            try
            {
                _vdfBackupService.CreateBackup(SteamPath, msg => _launcherLogService.Log("restore", msg));

                bool success = _vdfBackupService.RestoreBackup(SteamPath, timestamp, msg => _launcherLogService.Log("restore", msg));
                if (success)
                {
                    ShowToast("Copia de seguridad restaurada con éxito.");
                    if (TryLoadAccounts(out var accounts, out var error))
                    {
                        _cachedAccounts = accounts;
                        SendAccountsToWeb();
                    }
                    await HandleGetVdfBackupsAsync();
                }
                else
                {
                    ShowLaunchFailure("No se pudo restaurar la copia de seguridad seleccionada. Revisa los logs.");
                }
            }
            finally
            {
                ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        private async Task HandleGetBackupSyncConfigAsync()
        {
            try
            {
                var settings = _launcherSettingsService.Load();
                PostMessageToWeb(new
                {
                    type = "backupSyncConfig",
                    data = new
                    {
                        enabled = settings.BackupSyncEnabled,
                        provider = settings.BackupSyncProvider,
                        localPath = settings.BackupSyncLocalPath,
                        clientId = settings.BackupSyncClientId,
                        clientSecret = settings.BackupSyncClientSecret,
                        refreshToken = settings.BackupSyncRefreshToken,
                        folderId = settings.BackupSyncFolderId
                    }
                });
            }
            catch (Exception ex)
            {
                _launcherLogService.Log(WebViewBridgeLogSource, $"Failed to get backup sync config: {ex.Message}");
            }
            await Task.CompletedTask;
        }

        private async Task HandleSaveBackupSyncConfigAsync(JObject config)
        {
            try
            {
                var settings = _launcherSettingsService.Load();
                settings.BackupSyncEnabled = config["enabled"]?.ToObject<bool>() ?? false;
                settings.BackupSyncProvider = config["provider"]?.ToString() ?? "gdrive";
                settings.BackupSyncLocalPath = config["localPath"]?.ToString() ?? string.Empty;
                settings.BackupSyncClientId = config["clientId"]?.ToString() ?? string.Empty;
                settings.BackupSyncClientSecret = config["clientSecret"]?.ToString() ?? string.Empty;
                settings.BackupSyncRefreshToken = config["refreshToken"]?.ToString() ?? string.Empty;
                settings.BackupSyncFolderId = config["folderId"]?.ToString() ?? string.Empty;

                _launcherSettings = _launcherSettingsService.Save(settings);
                await HandleGetBackupSyncConfigAsync();
                ShowToast("Configuración de sincronización de respaldos guardada.");
            }
            catch (Exception ex)
            {
                _launcherLogService.Log(WebViewBridgeLogSource, $"Failed to save backup sync config: {ex.Message}");
                ShowLaunchFailure($"No se pudo guardar la configuración de sincronización: {ex.Message}");
            }
        }

        private async Task HandleTestSyncConnectionAsync()
        {
            try
            {
                var result = await _backupSyncService.TestConnectionAsync();
                PostMessageToWeb(new
                {
                    type = "testSyncConnectionResult",
                    data = result
                });
            }
            catch (Exception ex)
            {
                PostMessageToWeb(new
                {
                    type = "testSyncConnectionResult",
                    data = $"FAIL: {ex.Message}"
                });
            }
        }

        private async Task HandleBrowseBackupSyncLocalPathAsync()
        {
            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = "Seleccionar carpeta local o de red (NAS) para sincronización de respaldos",
                ShowNewFolderButton = true
            };

            var win32Window = new WindowWrapper(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            if (dialog.ShowDialog(win32Window) == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                var settings = _launcherSettingsService.Load();
                settings.BackupSyncLocalPath = dialog.SelectedPath;
                _launcherSettings = _launcherSettingsService.Save(settings);
                await HandleGetBackupSyncConfigAsync();
                ShowToast("Ruta local/NAS para respaldos actualizada.");
            }
            await Task.CompletedTask;
        }

        private async Task HandleStartBackupSyncOAuthAsync()
        {
            try
            {
                ShowToast("Iniciando autenticación interactiva de Google en tu navegador...");
                var result = await _backupSyncService.StartOAuthFlowAsync();
                
                await HandleGetBackupSyncConfigAsync();
                
                if (result.StartsWith("SUCCESS"))
                {
                    ShowToast("Cuenta de Google Drive vinculada con éxito.");
                }
                else
                {
                    ShowLaunchFailure($"Error de vinculación: {result}");
                }
            }
            catch (Exception ex)
            {
                ShowLaunchFailure($"Error al iniciar la autenticación: {ex.Message}");
            }
        }
    }
}


