using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Handlers
{
    public interface IMainWindowContext
    {
        string? SteamPath { get; }
        LauncherSettingsModel LauncherSettings { get; }

        Task<CancellationTokenSource?> AcquireCancellableSteamWorkflowAsync(string busyMessage);
        void ReleaseCancellableSteamWorkflow(CancellationTokenSource? cts);

        SteamAccountModel? ResolveAccountOrShowFailure(string steamId, string accountName);
        void ShowLaunchFailure(string message);
        void ShowToast(string message);
        void PersistLogs(string source, IEnumerable<string> logs);
        Task ExecuteUserDataOperationAsync(string logSource, Func<GameUserDataOperationResult> operation);

        void SendAccountsToWeb(bool silentFailure = false);
        Task SendGamesToWebAsync();
        bool IsSteamRunning();
        void ClearRegistryForRemovedAccount(string accountName, Action<string> log);
        void PostMessageToWeb(object data);
        void HandleLauncherCacheResetRequest();
        void ShowLauncherFromTray();
        void ShowInformationMessage(string message, string caption);
        void InvokeOnUIThread(Action action);
    }
}
