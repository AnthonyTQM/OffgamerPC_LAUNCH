using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;

namespace OffgamerPC_LAUNCH.Handlers
{
    public class EpicEaWebHandler
    {
        private readonly IMainWindowContext _context;
        private readonly IEpicAccountSwitcher _epicAccountSwitcher;
        private readonly IEaAccountSwitcher _eaAccountSwitcher;

        private readonly List<MockAccountDto> _epicAccounts = new()
        {
            new MockAccountDto { AccountId = "epic_user_1", AccountName = "epic_user_1", DisplayName = "Epic Gamer 1", IsCurrentAccount = true },
            new MockAccountDto { AccountId = "epic_user_2", AccountName = "epic_user_2", DisplayName = "Epic Gamer 2", IsCurrentAccount = false },
            new MockAccountDto { AccountId = "fail_user", AccountName = "fail_user", DisplayName = "Epic Failure User", IsCurrentAccount = false }
        };

        private readonly List<MockAccountDto> _eaAccounts = new()
        {
            new MockAccountDto { AccountId = "ea_user_1", AccountName = "ea_user_1", DisplayName = "EA Player 1", IsCurrentAccount = true },
            new MockAccountDto { AccountId = "ea_user_2", AccountName = "ea_user_2", DisplayName = "EA Player 2", IsCurrentAccount = false }
        };

        public EpicEaWebHandler(
            IMainWindowContext context,
            IEpicAccountSwitcher epicAccountSwitcher,
            IEaAccountSwitcher eaAccountSwitcher)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _epicAccountSwitcher = epicAccountSwitcher ?? throw new ArgumentNullException(nameof(epicAccountSwitcher));
            _eaAccountSwitcher = eaAccountSwitcher ?? throw new ArgumentNullException(nameof(eaAccountSwitcher));
        }

        public void SendEpicAccountsToWeb()
        {
            _context.PostMessageToWeb(new
            {
                type = "epicAccounts",
                data = _epicAccounts
            });
        }

        public void SendEaAccountsToWeb()
        {
            _context.PostMessageToWeb(new
            {
                type = "eaAccounts",
                data = _eaAccounts
            });
        }

        public async Task HandleEpicAccountSwitchAsync(string accountId, string accountName, bool offline)
        {
            try
            {
                _context.ShowToast($"Iniciando cambio a cuenta Epic: {accountName ?? accountId}...");
                var result = await _epicAccountSwitcher.SwitchAccountAsync(accountId);
                
                _context.PersistLogs("epic-switch", result.Logs);
                
                if (result.Success)
                {
                    foreach (var acc in _epicAccounts)
                    {
                        acc.IsCurrentAccount = (acc.AccountId == accountId);
                    }
                    _context.ShowToast(result.Message);
                    SendEpicAccountsToWeb();
                }
                else
                {
                    _context.ShowLaunchFailure(result.Message);
                }
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"Error al cambiar de cuenta Epic: {ex.Message}");
            }
        }

        public async Task HandleEaAccountSwitchAsync(string accountId, string accountName, bool offline)
        {
            try
            {
                _context.ShowToast($"Iniciando cambio a cuenta EA: {accountName ?? accountId}...");
                var result = await _eaAccountSwitcher.SwitchAccountAsync(accountId);
                
                _context.PersistLogs("ea-switch", result.Logs);
                
                if (result.Success)
                {
                    foreach (var acc in _eaAccounts)
                    {
                        acc.IsCurrentAccount = (acc.AccountId == accountId);
                    }
                    _context.ShowToast(result.Message);
                    SendEaAccountsToWeb();
                }
                else
                {
                    _context.ShowLaunchFailure(result.Message);
                }
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"Error al cambiar de cuenta EA: {ex.Message}");
            }
        }

        public void HandleOpenEpicAccountLogin()
        {
            int nextId = _epicAccounts.Count + 1;
            var newAcc = new MockAccountDto
            {
                AccountId = $"epic_user_{nextId}",
                AccountName = $"epic_user_{nextId}",
                DisplayName = $"Epic Gamer {nextId}",
                IsCurrentAccount = false
            };
            _epicAccounts.Add(newAcc);
            _context.ShowToast($"Nueva cuenta de Epic Games añadida: {newAcc.DisplayName}");
            SendEpicAccountsToWeb();
        }

        public void HandleOpenEaAccountLogin()
        {
            int nextId = _eaAccounts.Count + 1;
            var newAcc = new MockAccountDto
            {
                AccountId = $"ea_user_{nextId}",
                AccountName = $"ea_user_{nextId}",
                DisplayName = $"EA Player {nextId}",
                IsCurrentAccount = false
            };
            _eaAccounts.Add(newAcc);
            _context.ShowToast($"Nueva cuenta de EA App añadida: {newAcc.DisplayName}");
            SendEaAccountsToWeb();
        }

        public void HandleDeleteEpicAccount(string accountId)
        {
            var acc = _epicAccounts.Find(a => a.AccountId == accountId);
            if (acc != null)
            {
                _epicAccounts.Remove(acc);
                _context.ShowToast($"Cuenta {acc.DisplayName} eliminada de Epic Games Switcher.");
                SendEpicAccountsToWeb();
            }
        }

        public void HandleDeleteEaAccount(string accountId)
        {
            var acc = _eaAccounts.Find(a => a.AccountId == accountId);
            if (acc != null)
            {
                _eaAccounts.Remove(acc);
                _context.ShowToast($"Cuenta {acc.DisplayName} eliminada de EA App Switcher.");
                SendEaAccountsToWeb();
            }
        }

        public class MockAccountDto
        {
            public string AccountId { get; set; } = string.Empty;
            public string AccountName { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public bool IsCurrentAccount { get; set; }
        }
    }
}
