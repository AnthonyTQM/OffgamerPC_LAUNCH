namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Abstracción para leer información de Steam del registro de Windows.
    /// Permite testear servicios que dependen del registro sin tocar HKCU real.
    /// </summary>
    public interface ISteamRegistryReader
    {
        /// <summary>
        /// Lee el usuario configurado para autologin en Steam.
        /// </summary>
        string GetAutoLoginUser();
    }
}
