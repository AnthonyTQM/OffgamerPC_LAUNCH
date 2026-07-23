using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Define el escaneo de bibliotecas de Steam para construir el catalogo de juegos instalados.
    /// </summary>
    public interface ISteamGameDetectionService
    {
        /// <summary>
        /// Recorre la instalacion de Steam y devuelve los juegos encontrados junto con un log del proceso.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <returns>Resultado del escaneo.</returns>
        GameDetectionResult GetInstalledGames(string steamPath);
    }
}
