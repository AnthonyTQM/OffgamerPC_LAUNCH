using System;
using OffgamerPC_LAUNCH.UbisoftOffline.Models;

namespace OffgamerPC_LAUNCH.UbisoftOffline.Services
{
    /// <summary>
    /// Contrato del modulo que corta y restaura la conectividad necesaria para ciertos juegos de Ubisoft.
    /// </summary>
    public interface IUbisoftOfflineService : IDisposable
    {
        /// <summary>
        /// Se dispara cuando cambia el estado interno y la UI debe refrescar su snapshot.
        /// </summary>
        event EventHandler? StateChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo.
        /// </summary>
        /// <returns>Snapshot consumible por la interfaz.</returns>
        UbisoftOfflineSnapshotModel GetSnapshot();

        /// <summary>
        /// Activa el flujo offline modificando configuracion, procesos y reglas auxiliares.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        UbisoftOfflineCommandResult ActivateOfflineMode();

        /// <summary>
        /// Restaura archivos y conectividad previamente intervenidos por el modulo.
        /// </summary>
        /// <param name="allowPartial">Permite continuar aunque falten algunos artefactos de recuperacion.</param>
        /// <param name="silent">Evita ciertos mensajes pensados para restauraciones automaticas.</param>
        /// <returns>Resultado resumido del comando.</returns>
        UbisoftOfflineCommandResult RestoreConnection(bool allowPartial = false, bool silent = false);

        /// <summary>
        /// Persiste una nueva configuracion del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        UbisoftOfflineCommandResult SaveConfiguration(UbisoftOfflineConfigModel config);

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        UbisoftOfflineCommandResult ResetConfiguration();

        /// <summary>
        /// Ejecuta comprobaciones de entorno sin cambiar estado persistente.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        UbisoftOfflineCommandResult RunDiagnostics();

        /// <summary>
        /// Ejecuta una deteccion puntual de juegos/procesos compatibles para validar la configuracion.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        UbisoftOfflineCommandResult TestDetection();
    }
}
