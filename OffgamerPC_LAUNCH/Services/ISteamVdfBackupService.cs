using System;
using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Interfaz para gestionar las copias de seguridad automáticas y la restauración de los archivos VDF de Steam.
    /// </summary>
    public interface ISteamVdfBackupService
    {
        /// <summary>
        /// Realiza una copia de seguridad de loginusers.vdf y config.vdf a la ruta centralizada de backups.
        /// Ambos archivos se guardan con la misma marca temporal para agruparlos como un punto de control.
        /// </summary>
        /// <param name="steamPath">Ruta raíz de Steam.</param>
        /// <param name="log">Callback opcional para registrar el proceso.</param>
        void CreateBackup(string steamPath, Action<string>? log = null);

        /// <summary>
        /// Obtiene la lista de copias de seguridad de VDF disponibles.
        /// </summary>
        /// <returns>Listado de copias de seguridad ordenadas de la más reciente a la más antigua.</returns>
        IReadOnlyList<VdfBackupEntry> GetBackups();

        /// <summary>
        /// Restaura un punto de control específico sobrescribiendo los archivos VDF activos.
        /// </summary>
        /// <param name="steamPath">Ruta raíz de Steam.</param>
        /// <param name="timestamp">Marca temporal que identifica la copia de seguridad.</param>
        /// <param name="log">Callback opcional para registrar el proceso.</param>
        /// <returns>True si la restauración fue exitosa.</returns>
        bool RestoreBackup(string steamPath, string timestamp, Action<string>? log = null);
    }

    /// <summary>
    /// Modelo que representa una entrada de copia de seguridad VDF.
    /// </summary>
    public class VdfBackupEntry
    {
        /// <summary>
        /// Marca temporal cruda (formato yyyyMMdd_HHmmss_fff).
        /// </summary>
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>
        /// Representación legible para el usuario de la fecha y hora de creación.
        /// </summary>
        public string DateTime { get; set; } = string.Empty;

        /// <summary>
        /// Indica si la copia contiene loginusers.vdf.
        /// </summary>
        public bool HasLoginUsers { get; set; }

        /// <summary>
        /// Indica si la copia contiene config.vdf.
        /// </summary>
        public bool HasConfig { get; set; }
    }
}
