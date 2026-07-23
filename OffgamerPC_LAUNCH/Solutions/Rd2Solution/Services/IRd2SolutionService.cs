using System;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Models;

namespace OffgamerPC_LAUNCH.Solutions.Rd2Solution.Services
{
    /// <summary>
    /// Contrato del modulo que copia archivos empaquetados para aplicar la solucion de RD2.
    /// </summary>
    public interface IRd2SolutionService : IDisposable
    {
        /// <summary>
        /// Se dispara cuando cambia el estado interno y la UI debe refrescar.
        /// </summary>
        event EventHandler? StateChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo.
        /// </summary>
        /// <returns>Snapshot consumible por la interfaz.</returns>
        Rd2SolutionSnapshotModel GetSnapshot();

        /// <summary>
        /// Copia los archivos de la solucion hacia el directorio del juego y opcionalmente crea respaldo.
        /// </summary>
        /// <param name="gameDirOverride">Ruta opcional para sobrescribir temporalmente el directorio configurado.</param>
        /// <returns>Resultado resumido del comando.</returns>
        Rd2SolutionCommandResult ApplyFiles(string? gameDirOverride = null);

        /// <summary>
        /// Persiste una nueva configuracion del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        Rd2SolutionCommandResult SaveConfiguration(Rd2SolutionConfigModel config);

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        Rd2SolutionCommandResult ResetConfiguration();
    }
}
