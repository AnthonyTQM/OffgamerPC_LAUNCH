using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Define la logica de obtencion y derivacion de iconos para juegos instalados.
    /// </summary>
    public interface IGameIconResolverService
    {
        /// <summary>
        /// Obtiene el icono final priorizando assets ya resueltos en disco y ejecutables detectados.
        /// </summary>
        /// <param name="request">Datos base del juego.</param>
        /// <param name="installAssets">Resultado del escaneo de la carpeta de instalacion.</param>
        /// <param name="coverLocalPath">Ruta local de la portada resuelta, util como fallback visual.</param>
        /// <param name="log">Callback de trazas operativas.</param>
        /// <returns>Ruta del icono final que debe mostrarse.</returns>
        string ResolveIcon(GameArtworkRequest request, InstallFolderArtworkResult installAssets, string coverLocalPath, System.Action<string> log);

        /// <summary>
        /// Genera un icono utilizable a partir del recurso iconico embebido en un ejecutable del juego.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="executablePath">Ruta del ejecutable del que se extraera el icono.</param>
        /// <param name="log">Callback de trazas operativas.</param>
        /// <returns>Ruta del icono generado o una cadena vacia si no fue posible.</returns>
        string CreateCoverFromExecutableIcon(string appId, string executablePath, System.Action<string> log);
    }
}
