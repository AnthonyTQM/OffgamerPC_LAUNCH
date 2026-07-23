using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Defines the contract for switching Epic Games accounts.
    /// </summary>
    public interface IEpicAccountSwitcher
    {
        /// <summary>
        /// Switches the active account in the Epic Games launcher to the specified account.
        /// </summary>
        /// <param name="accountId">The identifier of the Epic account.</param>
        /// <returns>A task representing the asynchronous switch operation, returning the result of the switch.</returns>
        Task<AccountSwitchResult> SwitchAccountAsync(string accountId);
    }
}
