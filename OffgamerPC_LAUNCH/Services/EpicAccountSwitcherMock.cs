using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Mock implementation of <see cref="IEpicAccountSwitcher"/> for testing and UI flow validation.
    /// </summary>
    public class EpicAccountSwitcherMock : IEpicAccountSwitcher
    {
        private readonly ILauncherLogService _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="EpicAccountSwitcherMock"/> class.
        /// </summary>
        /// <param name="logger">The launcher log service.</param>
        public EpicAccountSwitcherMock(ILauncherLogService logger)
        {
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<AccountSwitchResult> SwitchAccountAsync(string accountId)
        {
            var result = new AccountSwitchResult();
            result.Logs.Add($"[EpicMock] Initiating account switch to: '{accountId}'");
            _logger.Log("epic-switcher-mock", $"Initiating account switch to: {accountId}");

            // Simulate small delay
            await Task.Delay(500);

            if (string.IsNullOrWhiteSpace(accountId))
            {
                result.Success = false;
                result.Message = "Account ID cannot be empty.";
                result.Logs.Add("[EpicMock] Failed: Account ID is empty.");
                _logger.Log("epic-switcher-mock", "Failed: Account ID is empty.");
                return result;
            }

            if (accountId.Equals("fail", StringComparison.OrdinalIgnoreCase) ||
                accountId.StartsWith("fail_", StringComparison.OrdinalIgnoreCase))
            {
                result.Success = false;
                result.Message = $"Simulated Epic switch failure for account: {accountId}";
                result.Logs.Add($"[EpicMock] Failed: Simulated failure for account '{accountId}'");
                _logger.Log("epic-switcher-mock", $"Failed: Simulated failure for account {accountId}");
                return result;
            }

            result.Success = true;
            result.Message = $"Successfully switched Epic account to {accountId}.";
            result.Logs.Add($"[EpicMock] Success: Account switched to '{accountId}'");
            _logger.Log("epic-switcher-mock", $"Success: Account switched to {accountId}");
            return result;
        }
    }
}
