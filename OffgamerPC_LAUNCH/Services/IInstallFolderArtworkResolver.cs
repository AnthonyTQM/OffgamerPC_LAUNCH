using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Encapsula la inspeccion de carpetas de instalacion para encontrar imagenes y ejecutables representativos.
    /// </summary>
    public interface IInstallFolderArtworkResolver
    {
        /// <summary>
        /// Escanea la carpeta del juego y devuelve los mejores candidatos visuales detectados.
        /// </summary>
        /// <param name="installPath">Ruta absoluta de instalacion.</param>
        /// <param name="gameName">Nombre del juego usado para heuristicas de prioridad.</param>
        /// <param name="log">Callback de trazas detalladas.</param>
        /// <returns>Resultado del escaneo con imagenes y ejecutables candidatos.</returns>
        InstallFolderArtworkResult Scan(string installPath, string gameName, System.Action<string> log);
    }
}
