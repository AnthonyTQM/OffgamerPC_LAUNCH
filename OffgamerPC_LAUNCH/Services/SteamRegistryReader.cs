using System;
using Microsoft.Win32;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Implementación concreta que lee el registro de Windows para Steam.
    /// </summary>
    public class SteamRegistryReader : ISteamRegistryReader
    {
        /// <summary>
        /// Lee el usuario configurado para autologin en Steam usando HKCU.
        /// </summary>
        public string GetAutoLoginUser()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                return key?.GetValue("AutoLoginUser")?.ToString()?.Trim() ?? string.Empty;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return string.Empty;
            }
        }
    }
}
