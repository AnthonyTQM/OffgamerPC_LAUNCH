using System;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Models;

namespace OffgamerPC_LAUNCH.Solutions.Ac1Patch.Services
{
    /// <summary>
    /// Contrato del modulo que aplica y revierte la solucion especifica para Assassin's Creed 1.
    /// </summary>
    public interface IAc1PatchService : IDisposable
    {
        /// <summary>
        /// Se dispara cuando cambia el estado interno y la UI debe refrescar el snapshot.
        /// </summary>
        event EventHandler? StateChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo.
        /// </summary>
        /// <returns>Snapshot consumible por la interfaz.</returns>
        Ac1PatchSnapshotModel GetSnapshot();

        /// <summary>
        /// Aplica el bloqueo de hosts y los parches binarios configurados.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        Ac1PatchCommandResult ApplyFix();

        /// <summary>
        /// Revierte los cambios administrados por el modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        Ac1PatchCommandResult UndoFix();

        /// <summary>
        /// Ejecuta comprobaciones sin modificar archivos para diagnosticar el entorno.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        Ac1PatchCommandResult RunDiagnostics();

        /// <summary>
        /// Persiste una nueva configuracion del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        Ac1PatchCommandResult SaveConfiguration(Ac1PatchConfigModel config);

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        Ac1PatchCommandResult ResetConfiguration();
    }
}
