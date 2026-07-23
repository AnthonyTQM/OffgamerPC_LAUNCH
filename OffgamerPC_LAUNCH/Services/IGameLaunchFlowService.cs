using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Orquesta los flujos de lanzamiento visibles desde la interfaz, incluida la reanudacion tras seleccionar cuenta.
    /// </summary>
    public interface IGameLaunchFlowService
    {
        Task LaunchGameAsync(LaunchRequest request);
        Task ActivateDenuvoGameAsync(LaunchRequest request);
        Task AssignAccountAndResumeAsync(string appId, string steamId);
        Task ClearAccountAsync(string appId);
        void ClearPendingForSteamId(string steamId);
        Task BackupGameUserDataAsync(string appId, string steamId, string gameName);
        Task RestoreGameUserDataAsync(string appId, string steamId, string gameName);
        Task CopyGameUserDataAsync(string appId, string sourceSteamId, string targetSteamId, string gameName);
    }
}
