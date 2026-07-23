using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Defines the contract for switching EA (Electronic Arts) accounts.
    /// </summary>
    public interface IEaAccountSwitcher
    {
        /// <summary>
        /// Switches the active account in the EA Desktop launcher to the specified account.
        /// </summary>
        /// <param name="accountId">The identifier of the EA account.</param>
        /// <returns>A task representing the asynchronous switch operation, returning the result of the switch.</returns>
        Task<AccountSwitchResult> SwitchAccountAsync(string accountId);
    }
}
