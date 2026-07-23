using System.Configuration;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using OffgamerPC_LAUNCH.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using OffgamerPC_LAUNCH.UbisoftOffline.Services;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Services;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Services;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Services;

namespace OffgamerPC_LAUNCH;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private const string LauncherAppUserModelId = "OffgamerPC.Launcher";
    private readonly IHost _host;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appID);

    public App()
    {
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                // Infraestructura
                services.AddSingleton<ILauncherLogService, LauncherLogService>();
                services.AddSingleton<ISteamVdfBackupService, SteamVdfBackupService>();
                services.AddSingleton<IBackupSyncService, BackupSyncService>();
                services.AddSingleton<ILauncherUpdateService, GitHubLauncherUpdateService>();
                services.AddSingleton<ISteamLoginUsersStore, SteamLoginUsersStore>();
                services.AddSingleton<ISteamRegistryReader, SteamRegistryReader>();
                services.AddSingleton<IArtworkCacheService, ArtworkCacheService>();

                // Resolvers y Arte
                services.AddSingleton<ILocalArtworkResolver, LocalArtworkResolver>();
                services.AddSingleton<IOnlineArtworkResolver, OnlineArtworkResolver>();
                services.AddSingleton<IInstallFolderArtworkResolver, InstallFolderArtworkResolver>();
                services.AddSingleton<IGameIconResolverService, GameIconResolverService>();
                services.AddSingleton<IGameArtworkService, GameArtworkService>();

                // Core Services
                services.AddSingleton<ISteamAccountService, SteamAccountService>();
                services.AddSingleton<LauncherSettingsService>();
                services.AddSingleton<GameSaveBackupService>();
                services.AddSingleton<GameUserDataService>();
                services.AddSingleton<IGameActionService, GameActionService>();
                services.AddSingleton<IShortcutService, ShortcutService>();
                services.AddSingleton<ILaunchArgumentHandler, LaunchArgumentHandler>();
                services.AddSingleton<IOfflineLaunchService, OfflineLaunchService>();
                services.AddSingleton<IGameAccountResolverService, SteamGameAccountResolverService>();
                services.AddSingleton<ISteamGameDetectionService, SteamGameDetectionService>();
                services.AddSingleton<IGameLaunchCoordinatorService, GameLaunchCoordinatorService>();

                // Epic & EA Switchers
                services.AddSingleton<IEpicAccountSwitcher, EpicAccountSwitcherMock>();
                services.AddSingleton<IEaAccountSwitcher, EaAccountSwitcherMock>();

                // Soluciones
                services.AddSingleton<ISystemFirewallService, SystemFirewallService>();
                services.AddSingleton<IUbisoftOfflineService, UbisoftOfflineService>();
                services.AddSingleton<IAc1PatchService, Ac1PatchService>();
                services.AddSingleton<IRd2SolutionService, Rd2SolutionService>();
                services.AddSingleton<IDownloadableFixesCatalogService, DownloadableFixesCatalogService>();

                // UI Principal
                services.AddTransient<MainWindow>();
            })
            .Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        LauncherPaths.EnsureDirectories();
        RegisterCrashHandlers();
        SetCurrentProcessExplicitAppUserModelID(LauncherAppUserModelId);

        await _host.StartAsync();

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        mainWindow.Show();

        base.OnStartup(e);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        await _host.StopAsync();
        _host.Dispose();
        base.OnExit(e);
    }

    private void RegisterCrashHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            WriteCrashLog("DispatcherUnhandledException", args.Exception.ToString());
            args.Handled = false;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            WriteCrashLog("AppDomainUnhandledException", args.ExceptionObject?.ToString() ?? "Unknown exception");
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            WriteCrashLog("UnobservedTaskException", args.Exception.ToString());
            args.SetObserved();
        };
    }

    private static void WriteCrashLog(string source, string details)
    {
        try
        {
            Directory.CreateDirectory(LauncherPaths.CrashRoot);
            var filePath = Path.Combine(
                LauncherPaths.CrashRoot,
                $"crash-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.log");

            var builder = new StringBuilder();
            builder.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            builder.AppendLine($"Source: {source}");
            builder.AppendLine($"Process: {Environment.ProcessPath}");
            builder.AppendLine();
            builder.AppendLine(details ?? string.Empty);

            File.WriteAllText(filePath, builder.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            try
            {
                var eventLog = new EventLog("Application") { Source = "Application Error" };
                eventLog.WriteEntry($"OffgamerPC Launcher Crash: {source}\n{details}\n\nLog writing failed: {ex.Message}", EventLogEntryType.Error);
            }
            catch
            {
                // Absolute worst case fallback, prevent recursive crash
            }
        }
    }
}
