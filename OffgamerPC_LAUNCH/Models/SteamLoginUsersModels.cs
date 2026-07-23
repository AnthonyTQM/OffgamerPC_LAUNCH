namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Representa una entrada individual del archivo loginusers.vdf ya normalizada para consumo del launcher.
    /// </summary>
    public class SteamLoginUserEntry
    {
        /// <summary>
        /// SteamId64 del usuario.
        /// </summary>
        public string SteamId { get; init; } = string.Empty;

        /// <summary>
        /// Account name tecnico persistido por Steam.
        /// </summary>
        public string AccountName { get; init; } = string.Empty;

        /// <summary>
        /// Nombre publico de la cuenta mostrado en el cliente.
        /// </summary>
        public string PersonaName { get; init; } = string.Empty;

        /// <summary>
        /// Timestamp textual reportado por Steam para ordenar actividad reciente.
        /// </summary>
        public string Timestamp { get; init; } = "0";

        /// <summary>
        /// Indica si Steam recuerda la contrasena para la cuenta.
        /// </summary>
        public bool RememberPassword { get; init; }

        /// <summary>
        /// Marca la cuenta que Steam considera usada mas recientemente.
        /// </summary>
        public bool MostRecent { get; init; }

        /// <summary>
        /// Indica si la entrada quedo marcada para iniciar sin conexion.
        /// </summary>
        public bool WantsOfflineMode { get; init; }

        /// <summary>
        /// Indica si Steam debe omitir la advertencia previa al modo offline para esta cuenta.
        /// </summary>
        public bool SkipOfflineModeWarning { get; init; }

        /// <summary>
        /// Indica si la cuenta puede participar en autologin sin pedir seleccion manual.
        /// </summary>
        public bool AllowAutoLogin { get; init; }
    }
}
