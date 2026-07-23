using System;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models;

namespace OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Services
{
    /// <summary>
    /// Contrato del modulo que sincroniza un catalogo remoto de fixes descargables y los aplica sobre juegos detectados.
    /// </summary>
    public interface IDownloadableFixesCatalogService : IDisposable
    {
        /// <summary>
        /// Se dispara cuando cambia el estado interno y la UI debe refrescar el snapshot.
        /// </summary>
        event EventHandler? StateChanged;

        /// <summary>
        /// Se dispara para notificar el progreso de una descarga en curso.
        /// </summary>
        event EventHandler<DownloadProgressEventArgs>? DownloadProgressChanged;

        /// <summary>
        /// Obtiene una fotografia completa del estado actual del modulo.
        /// </summary>
        /// <returns>Snapshot consumible por la interfaz.</returns>
        DownloadableFixesSnapshotModel GetSnapshot();

        /// <summary>
        /// Sincroniza el manifest del catalogo configurado y actualiza el cache local.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        DownloadableFixesCommandResult RefreshCatalog();

        /// <summary>
        /// Intenta refrescar el catalogo automaticamente solo si la configuracion lo permite.
        /// </summary>
        /// <returns>Resultado resumido del intento automatico.</returns>
        DownloadableFixesCommandResult AutoRefreshIfEnabled();

        /// <summary>
        /// Persiste una nueva configuracion general del modulo.
        /// </summary>
        /// <param name="config">Configuracion solicitada por la UI.</param>
        /// <returns>Resultado resumido del comando.</returns>
        DownloadableFixesCommandResult SaveConfiguration(DownloadableFixesConfigModel config);

        /// <summary>
        /// Restaura la configuracion predeterminada del modulo.
        /// </summary>
        /// <returns>Resultado resumido del comando.</returns>
        DownloadableFixesCommandResult ResetConfiguration();

        /// <summary>
        /// Guarda o reemplaza la carpeta manual del juego para un fix concreto.
        /// </summary>
        /// <param name="fixId">Identificador del fix.</param>
        /// <param name="gameDir">Ruta del juego seleccionada manualmente.</param>
        /// <returns>Resultado resumido del comando.</returns>
        DownloadableFixesCommandResult SaveManualGameDirectory(string fixId, string gameDir);

        /// <summary>
        /// Elimina la carpeta manual almacenada para un fix concreto.
        /// </summary>
        /// <param name="fixId">Identificador del fix.</param>
        /// <returns>Resultado resumido del comando.</returns>
        DownloadableFixesCommandResult ClearManualGameDirectory(string fixId);

        /// <summary>
        /// Descarga si hace falta y aplica el fix solicitado sobre la instalacion resuelta del juego.
        /// </summary>
        /// <param name="fixId">Identificador del fix.</param>
        /// <returns>Resultado resumido del comando.</returns>
        DownloadableFixesCommandResult ApplyFix(string fixId);
    }
}
