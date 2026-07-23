using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;

namespace OffgamerPC_LAUNCH.Handlers
{
    public class AccountWebHandler
    {
        private readonly IMainWindowContext _context;
        private readonly IOfflineLaunchService _offlineLaunchService;
        private readonly ISteamLoginUsersStore _loginUsersStore;
        private readonly IGameAccountResolverService _gameAccountResolver;
        private readonly ISteamAccountService _steamAccountService;
        private readonly GameUserDataService _gameUserDataService;
        private readonly IShortcutService _shortcutService;
        private readonly IGameLaunchFlowService _gameLaunchFlowService;

        public AccountWebHandler(
            IMainWindowContext context,
            IOfflineLaunchService offlineLaunchService,
            ISteamLoginUsersStore loginUsersStore,
            IGameAccountResolverService gameAccountResolver,
            ISteamAccountService steamAccountService,
            GameUserDataService gameUserDataService,
            IShortcutService shortcutService,
            IGameLaunchFlowService gameLaunchFlowService)
        {
            _context = context;
            _offlineLaunchService = offlineLaunchService;
            _loginUsersStore = loginUsersStore;
            _gameAccountResolver = gameAccountResolver;
            _steamAccountService = steamAccountService;
            _gameUserDataService = gameUserDataService;
            _shortcutService = shortcutService;
            _gameLaunchFlowService = gameLaunchFlowService;
        }

        public async Task HandleAccountSwitchAsync(string steamId, string accountName, bool offline, int personaState = -1)
        {
            var workflowCancellation = await _context.AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operación de Steam en curso. Espera a que termine antes de cambiar de cuenta.");
            if (workflowCancellation == null)
            {
                _context.ShowToast("Ya hay una operación de Steam en curso. Espera a que termine antes de cambiar de cuenta.");
                return;
            }

            try
            {
                var account = _context.ResolveAccountOrShowFailure(steamId, accountName);
                if (account == null)
                {
                    return;
                }

                var result = await _offlineLaunchService.SwitchAccountAndLaunchAsync(
                    _context.SteamPath!,
                    account,
                    string.Empty,
                    account.Name,
                    offline,
                    personaState,
                    workflowCancellation.Token);

                if (result.Cancelled)
                {
                    _context.PersistLogs("account-switch", result.Logs);
                    return;
                }

                _context.PersistLogs("account-switch", result.Logs);
                if (!result.Success)
                {
                    _context.ShowLaunchFailure(result.Message);
                    return;
                }

                _context.ShowToast(result.Message);
                _context.SendAccountsToWeb();
            }
            finally
            {
                _context.ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        public async Task HandleAccountRepairAsync(string steamId, string accountName, RepairLevel repairLevel)
        {
            var workflowCancellation = await _context.AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operación de Steam en curso. Espera a que termine antes de reparar otra cuenta.");
            if (workflowCancellation == null)
            {
                _context.ShowToast("Ya hay una operación de Steam en curso. Espera a que termine antes de reparar otra cuenta.");
                return;
            }

            try
            {
                var account = _context.ResolveAccountOrShowFailure(steamId, accountName);
                if (account == null) return;

                var result = await _offlineLaunchService.RepairOfflineAccountStateAsync(_context.SteamPath!, account, repairLevel, workflowCancellation.Token);
                if (result.Cancelled)
                {
                    _context.PersistLogs("account-repair", result.Logs);
                    return;
                }

                _context.PersistLogs("account-repair", result.Logs);
                if (!result.Success)
                {
                    _context.ShowLaunchFailure(result.Message);
                    return;
                }

                _context.ShowToast(result.Message);
                _context.SendAccountsToWeb();
            }
            finally
            {
                _context.ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }

        public async Task HandleAccountDeleteAsync(string steamId, string accountName)
        {
            var workflowCancellation = await _context.AcquireCancellableSteamWorkflowAsync(
                "Ya hay una operación de Steam en curso. Espera a que termine antes de iniciar otro juego.");
            if (workflowCancellation == null)
            {
                _context.ShowToast("Ya hay una operacion de Steam en curso. Espera a que termine antes de eliminar una cuenta.");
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

                if (_context.IsSteamRunning())
                {
                    var message = "Cierra Steam por completo antes de eliminar una cuenta local.";
                    Log(message);
                    _context.PersistLogs("account-delete", logs);
                    _context.ShowLaunchFailure(message);
                    return;
                }

                var account = _context.ResolveAccountOrShowFailure(steamId, accountName);
                if (account == null) return;

                Log($"Deleting local Steam account {account.SteamId}.");
                if (!_loginUsersStore.TryRemoveUser(_context.SteamPath, account.SteamId, Log, out var removedUser))
                {
                    Log("The selected account could not be removed from loginusers.vdf.");
                    _context.PersistLogs("account-delete", logs);
                    _context.ShowLaunchFailure("No se pudo eliminar la cuenta local seleccionada.");
                    return;
                }

                var registryAccountName = string.IsNullOrWhiteSpace(removedUser?.AccountName)
                    ? account.AccountName
                    : removedUser!.AccountName;
                _context.ClearRegistryForRemovedAccount(registryAccountName, Log);

                var clearedAssociations = _gameAccountResolver.ClearManualAssociationsForSteamId(account.SteamId);
                if (clearedAssociations > 0)
                {
                    Log($"Cleared {clearedAssociations} manual game associations tied to SteamID {account.SteamId}.");
                }

                _gameAccountResolver.RefreshCache(_context.SteamPath);

                _gameLaunchFlowService.ClearPendingForSteamId(account.SteamId);

                _context.PersistLogs("account-delete", logs);
                _context.SendAccountsToWeb();
                await _context.SendGamesToWebAsync();
            }
            finally
            {
                _context.ReleaseCancellableSteamWorkflow(workflowCancellation);
            }
        }
    }
}
