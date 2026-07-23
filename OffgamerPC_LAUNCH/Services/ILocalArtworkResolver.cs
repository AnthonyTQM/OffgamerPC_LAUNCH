using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Resuelve caratulas disponibles localmente antes de depender de descargas externas.
    /// </summary>
    public interface ILocalArtworkResolver
    {
        /// <summary>
        /// Busca la mejor portada disponible dentro de Steam, el cache o la carpeta del juego.
        /// </summary>
        /// <param name="request">Datos base del juego.</param>
        /// <param name="log">Callback de trazas operativas.</param>
        /// <returns>Ruta local o web de la caratula elegida.</returns>
        string ResolveCover(GameArtworkRequest request, System.Action<string> log);
    }
}
