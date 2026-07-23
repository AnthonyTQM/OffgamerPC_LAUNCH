using System.Threading.Tasks;

namespace OffgamerPC_LAUNCH.Services
{
    public interface IBackupSyncService
    {
        Task SyncSteamVdfBackupAsync(string timestamp);
        Task SyncGameUserDataAsync(string steamId, string appId);
        Task<string> TestConnectionAsync();
        Task<string> StartOAuthFlowAsync();
    }
}
