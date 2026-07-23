using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Orquesta la resolucion de artwork local y remoto para juegos detectados por el launcher.
    /// </summary>
    public interface IGameArtworkService
    {
        /// <summary>
        /// Resuelve la mejor combinacion posible de caratula e icono para un juego.
        /// </summary>
        /// <param name="request">Contexto minimo del juego y su instalacion.</param>
        /// <param name="log">Callback de trazas usado para explicar decisiones y fallbacks.</param>
        /// <returns>Assets resueltos listos para serializar hacia la UI.</returns>
        ResolvedGameArtwork Resolve(GameArtworkRequest request, System.Action<string> log);
    }
}
