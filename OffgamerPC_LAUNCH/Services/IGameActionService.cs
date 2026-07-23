namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Agrupa acciones del sistema operativo disparadas desde la UI sobre juegos y el cliente de Steam.
    /// </summary>
    public interface IGameActionService
    {
        /// <summary>
        /// Abre en el explorador la carpeta de instalacion de un juego.
        /// </summary>
        /// <param name="installPath">Ruta absoluta a abrir.</param>
        /// <returns><see langword="true"/> si el comando pudo lanzarse.</returns>
        bool OpenInstallFolder(string installPath);

        /// <summary>
        /// Pide a Steam abrir la ficha del juego en la biblioteca.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns><see langword="true"/> si el protocolo pudo ejecutarse.</returns>
        bool OpenInSteamLibrary(string appId);

        /// <summary>
        /// Abre la interfaz de login o selector de cuentas de Steam.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam usada para ubicar el ejecutable.</param>
        /// <returns><see langword="true"/> si el proceso pudo iniciarse.</returns>
        bool OpenSteamLogin(string steamPath);

        /// <summary>
        /// Abre el flujo de desinstalacion de Steam para un AppId concreto.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns><see langword="true"/> si Steam acepto la accion.</returns>
        bool OpenSteamUninstall(string appId);

        /// <summary>
        /// Abre una URL HTTP o HTTPS en el navegador predeterminado del sistema.
        /// </summary>
        /// <param name="url">Direccion absoluta que se quiere abrir.</param>
        /// <returns><see langword="true"/> si el sistema acepto la solicitud.</returns>
        bool OpenExternalUrl(string url);
    }
}
