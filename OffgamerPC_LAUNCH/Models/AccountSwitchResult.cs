using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Represents the result of an Epic or EA account switch operation.
    /// </summary>
    public class AccountSwitchResult
    {
        /// <summary>
        /// Gets or sets whether the account switch was successful.
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Gets or sets a message explaining the result.
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a list of diagnostic logs collected during the switch.
        /// </summary>
        public List<string> Logs { get; set; } = new();
    }
}
