namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Define el acceso a fuentes remotas de artwork cuando no hay assets locales suficientes.
    /// </summary>
    public interface IOnlineArtworkResolver
    {
        /// <summary>
        /// Descarga una caratula remota para el AppId indicado.
        /// </summary>
        /// <param name="appId">Identificador del juego.</param>
        /// <param name="log">Callback de trazas operativas.</param>
        /// <returns>Ruta local del archivo descargado o una cadena vacia si fallo.</returns>
        string DownloadCover(string appId, System.Action<string> log);
    }
}
