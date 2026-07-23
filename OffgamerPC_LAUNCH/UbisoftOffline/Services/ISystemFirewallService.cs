namespace OffgamerPC_LAUNCH.UbisoftOffline.Services
{
    /// <summary>
    /// Servicio para consultar el estado del Firewall de Windows y sus perfiles activos.
    /// </summary>
    public interface ISystemFirewallService
    {
        /// <summary>
        /// Determina si el servicio del Firewall de Windows ('MpsSvc') esta en ejecucion.
        /// </summary>
        bool IsFirewallServiceRunning();

        /// <summary>
        /// Determina si los perfiles de firewall activos estan habilitados.
        /// </summary>
        bool AreActiveProfilesEnabled();
    }
}
