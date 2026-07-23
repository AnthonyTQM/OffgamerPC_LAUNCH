using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Mock implementation of <see cref="IEaAccountSwitcher"/> for testing and UI flow validation.
    /// </summary>
    public class EaAccountSwitcherMock : IEaAccountSwitcher
    {
        private readonly ILauncherLogService _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="EaAccountSwitcherMock"/> class.
        /// </summary>
        /// <param name="logger">The launcher log service.</param>
        public EaAccountSwitcherMock(ILauncherLogService logger)
        {
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<AccountSwitchResult> SwitchAccountAsync(string accountId)
        {
            var result = new AccountSwitchResult();
            result.Logs.Add($"[EaMock] Initiating account switch to: '{accountId}'");
            _logger.Log("ea-switcher-mock", $"Initiating account switch to: {accountId}");

            // Simulate small delay
            await Task.Delay(500);

            if (string.IsNullOrWhiteSpace(accountId))
            {
                result.Success = false;
                result.Message = "Account ID cannot be empty.";
                result.Logs.Add("[EaMock] Failed: Account ID is empty.");
                _logger.Log("ea-switcher-mock", "Failed: Account ID is empty.");
                return result;
            }

            if (accountId.Equals("fail", StringComparison.OrdinalIgnoreCase) ||
                accountId.StartsWith("fail_", StringComparison.OrdinalIgnoreCase))
            {
                result.Success = false;
                result.Message = $"Simulated EA switch failure for account: {accountId}";
                result.Logs.Add($"[EaMock] Failed: Simulated failure for account '{accountId}'");
                _logger.Log("ea-switcher-mock", $"Failed: Simulated failure for account {accountId}");
                return result;
            }

            result.Success = true;
            result.Message = $"Successfully switched EA account to {accountId}.";
            result.Logs.Add($"[EaMock] Success: Account switched to '{accountId}'");
            _logger.Log("ea-switcher-mock", $"Success: Account switched to {accountId}");
            return result;
        }
    }
}
