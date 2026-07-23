namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Define el contrato para almacenar y publicar assets graficos resueltos para la interfaz web embebida.
    /// </summary>
    public interface IArtworkCacheService
    {
        /// <summary>
        /// Obtiene la carpeta raiz donde se mantiene el cache local de artwork.
        /// </summary>
        string CacheRoot { get; }

        /// <summary>
        /// Obtiene la carpeta especifica donde se guardan caratulas.
        /// </summary>
        string CoverCacheDirectory { get; }

        /// <summary>
        /// Obtiene la carpeta especifica donde se guardan iconos.
        /// </summary>
        string IconCacheDirectory { get; }

        /// <summary>
        /// Obtiene el host local usado para exponer archivos cacheados al WebView.
        /// </summary>
        string HostName { get; }

        /// <summary>
        /// Busca una caratula cacheada previamente para un AppId.
        /// </summary>
        /// <param name="appId">Identificador del juego.</param>
        /// <returns>Ruta absoluta cacheada o <see langword="null"/> si aun no existe.</returns>
        string? TryGetCachedCoverPath(string appId);

        /// <summary>
        /// Busca un icono cacheado previamente para un AppId.
        /// </summary>
        /// <param name="appId">Identificador del juego.</param>
        /// <returns>Ruta absoluta cacheada o <see langword="null"/> si aun no existe.</returns>
        string? TryGetCachedIconPath(string appId);

        /// <summary>
        /// Copia una caratula desde un archivo de origen hacia el cache administrado del launcher.
        /// </summary>
        /// <param name="appId">Identificador del juego.</param>
        /// <param name="sourcePath">Ruta del archivo fuente.</param>
        /// <returns>Ruta absoluta del archivo cacheado.</returns>
        string StoreCoverFromFile(string appId, string sourcePath);

        /// <summary>
        /// Persiste una caratula descargada en memoria dentro del cache del launcher.
        /// </summary>
        /// <param name="appId">Identificador del juego.</param>
        /// <param name="content">Contenido binario de la imagen.</param>
        /// <param name="extension">Extension de archivo a usar al guardar la imagen.</param>
        /// <returns>Ruta absoluta del archivo cacheado.</returns>
        string StoreCoverFromBytes(string appId, byte[] content, string extension);

        /// <summary>
        /// Convierte una ruta absoluta de caratula en una URL que la interfaz pueda solicitar via WebView.
        /// </summary>
        /// <param name="absolutePath">Ruta absoluta del archivo local.</param>
        /// <returns>Ruta web equivalente para uso en el frontend.</returns>
        string GetCoverWebPath(string absolutePath);

        /// <summary>
        /// Calcula la ruta donde debe escribirse el icono final de un AppId.
        /// </summary>
        /// <param name="appId">Identificador del juego.</param>
        /// <returns>Ruta absoluta de salida esperada.</returns>
        string GetIconOutputPath(string appId);
    }
}
