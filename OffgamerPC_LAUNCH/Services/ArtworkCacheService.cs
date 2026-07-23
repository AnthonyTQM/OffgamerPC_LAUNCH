using System;
using System.IO;
using System.Linq;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Implementa el cache local de caratulas e iconos consumido por la UI web embebida.
    /// </summary>
    public class ArtworkCacheService : IArtworkCacheService
    {
        /// <summary>
        /// Inicializa la estructura de carpetas y host local del cache de artwork.
        /// </summary>
        public ArtworkCacheService()
        {
            CacheRoot = LauncherPaths.ArtworkCacheRoot;

            CoverCacheDirectory = Path.Combine(CacheRoot, "covers");
            IconCacheDirectory = Path.Combine(CacheRoot, "icons");
            HostName = "resolvedartwork";

            Directory.CreateDirectory(CoverCacheDirectory);
            Directory.CreateDirectory(IconCacheDirectory);
        }

        /// <summary>
        /// Obtiene la carpeta raiz del cache.
        /// </summary>
        public string CacheRoot { get; }

        /// <summary>
        /// Obtiene la carpeta de caratulas.
        /// </summary>
        public string CoverCacheDirectory { get; }

        /// <summary>
        /// Obtiene la carpeta de iconos.
        /// </summary>
        public string IconCacheDirectory { get; }

        /// <summary>
        /// Obtiene el host local usado por WebView2 para servir archivos cacheados.
        /// </summary>
        public string HostName { get; }

        /// <summary>
        /// Busca una portada ya cacheada.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns>Ruta absoluta encontrada o <see langword="null"/>.</returns>
        public string? TryGetCachedCoverPath(string appId)
        {
            return Directory.Exists(CoverCacheDirectory)
                ? Directory.GetFiles(CoverCacheDirectory, $"{appId}.*", SearchOption.TopDirectoryOnly)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault()
                : null;
        }

        /// <summary>
        /// Busca un icono ya cacheado.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns>Ruta absoluta encontrada o <see langword="null"/>.</returns>
        public string? TryGetCachedIconPath(string appId)
        {
            var path = Path.Combine(IconCacheDirectory, $"{appId}.ico");
            return File.Exists(path) ? path : null;
        }

        /// <summary>
        /// Copia una portada desde un archivo de origen al cache administrado.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="sourcePath">Ruta del archivo fuente.</param>
        /// <returns>Ruta absoluta final dentro del cache.</returns>
        public string StoreCoverFromFile(string appId, string sourcePath)
        {
            var extension = NormalizeExtension(Path.GetExtension(sourcePath));
            var destinationPath = Path.Combine(CoverCacheDirectory, $"{appId}{extension}");

            RemoveDuplicateCoverEntries(appId, destinationPath);
            if (!string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(sourcePath, destinationPath, true);
            }

            File.SetLastWriteTimeUtc(destinationPath, DateTime.UtcNow);
            return destinationPath;
        }

        /// <summary>
        /// Persiste una portada descargada en memoria dentro del cache.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="content">Contenido binario a guardar.</param>
        /// <param name="extension">Extension de archivo sugerida.</param>
        /// <returns>Ruta absoluta final dentro del cache.</returns>
        public string StoreCoverFromBytes(string appId, byte[] content, string extension)
        {
            var normalizedExtension = NormalizeExtension(extension);
            var destinationPath = Path.Combine(CoverCacheDirectory, $"{appId}{normalizedExtension}");
            RemoveDuplicateCoverEntries(appId, destinationPath);
            File.WriteAllBytes(destinationPath, content);
            File.SetLastWriteTimeUtc(destinationPath, DateTime.UtcNow);
            return destinationPath;
        }

        /// <summary>
        /// Convierte una ruta absoluta cacheada a la URL local consumible por la UI.
        /// </summary>
        /// <param name="absolutePath">Ruta absoluta del archivo.</param>
        /// <returns>Ruta web equivalente.</returns>
        public string GetCoverWebPath(string absolutePath)
        {
            var relativePath = Path.GetRelativePath(CacheRoot, absolutePath).Replace("\\", "/");
            return $"https://{HostName}/{relativePath}";
        }

        /// <summary>
        /// Calcula la ruta final esperada para un icono cacheado.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns>Ruta absoluta de salida.</returns>
        public string GetIconOutputPath(string appId)
        {
            return Path.Combine(IconCacheDirectory, $"{appId}.ico");
        }

        private void RemoveDuplicateCoverEntries(string appId, string keepPath)
        {
            if (!Directory.Exists(CoverCacheDirectory))
            {
                return;
            }

            foreach (var existingPath in Directory.GetFiles(CoverCacheDirectory, $"{appId}.*", SearchOption.TopDirectoryOnly))
            {
                if (string.Equals(existingPath, keepPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    File.Delete(existingPath);
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
            }
        }

        private static string NormalizeExtension(string extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
            {
                return ".jpg";
            }

            var normalized = extension.StartsWith('.') ? extension : $".{extension}";
            return normalized.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => ".jpg",
                ".png" => ".png",
                ".bmp" => ".bmp",
                ".webp" => ".webp",
                _ => ".jpg"
            };
        }
    }
}
