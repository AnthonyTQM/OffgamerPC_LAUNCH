using System;
using System.Threading;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Consulta, descarga y ejecuta actualizaciones verificadas del launcher.
    /// </summary>
    public interface ILauncherUpdateService
    {
        Version CurrentVersion { get; }
        string RepositoryUrl { get; }

        Task<LauncherUpdateInfo> CheckForUpdatesAsync(CancellationToken cancellationToken = default);

        Task<string> DownloadInstallerAsync(
            LauncherUpdateInfo update,
            IProgress<int>? progress = null,
            CancellationToken cancellationToken = default);

        bool LaunchInstaller(string installerPath);
    }
}
