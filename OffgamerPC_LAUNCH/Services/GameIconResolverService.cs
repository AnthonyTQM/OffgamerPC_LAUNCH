using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OffgamerPC_LAUNCH.Models;
using Icon = System.Drawing.Icon;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Resuelve iconos de juegos y genera fallbacks visuales a partir de ejecutables o imagenes existentes.
    /// </summary>
    /// <remarks>
    /// Este servicio intenta preservar primero los iconos nativos del juego y, si eso no es posible, sintetiza
    /// recursos compatibles con Windows usando la caratula o el icono embebido en los binarios detectados.
    /// </remarks>
    public class GameIconResolverService : IGameIconResolverService
    {
        private readonly IArtworkCacheService _artworkCacheService;

        /// <summary>
        /// Inicializa el resolvedor de iconos con acceso a la cache persistente.
        /// </summary>
        /// <param name="artworkCacheService">Servicio que administra rutas y almacenamiento de artwork generado.</param>
        public GameIconResolverService(IArtworkCacheService artworkCacheService)
        {
            _artworkCacheService = artworkCacheService;
        }

        /// <summary>
        /// Determina el icono mas apropiado para el juego usando ejecutables, cache e imagenes locales.
        /// </summary>
        /// <param name="request">Contexto del juego para el que se esta generando el icono.</param>
        /// <param name="installAssets">Recursos detectados en la carpeta de instalacion.</param>
        /// <param name="coverLocalPath">Ruta de la caratula ya consolidada, util como ultimo fallback.</param>
        /// <param name="log">Callback opcional para registrar el origen del icono elegido.</param>
        /// <returns>Ruta al icono o ejecutable final que se usara en shortcuts y vistas del lanzador.</returns>
        public string ResolveIcon(GameArtworkRequest request, InstallFolderArtworkResult installAssets, string coverLocalPath, Action<string> log)
        {
            if (!string.IsNullOrWhiteSpace(installAssets.PrimaryExecutablePath))
            {
                // El ejecutable principal se prueba primero porque suele exponer el icono real del juego en Windows.
                var fromPrimary = CreateIconFromExecutable(request.AppId, installAssets.PrimaryExecutablePath, log);
                if (!string.IsNullOrWhiteSpace(fromPrimary))
                {
                    return fromPrimary;
                }
            }

            if (!string.IsNullOrWhiteSpace(installAssets.SecondaryExecutablePath))
            {
                var fromSecondary = CreateIconFromExecutable(request.AppId, installAssets.SecondaryExecutablePath, log);
                if (!string.IsNullOrWhiteSpace(fromSecondary))
                {
                    return fromSecondary;
                }
            }

            var cachedIcon = _artworkCacheService.TryGetCachedIconPath(request.AppId);
            // Reutiliza el ICO cacheado si parece valido para no regenerarlo en cada deteccion.
            if (IsUsableCachedIcon(cachedIcon))
            {
                return cachedIcon!;
            }

            if (!string.IsNullOrWhiteSpace(installAssets.BestImagePath))
            {
                var fromImage = CreateIconFromImage(request.AppId, installAssets.BestImagePath, log);
                if (!string.IsNullOrWhiteSpace(fromImage))
                {
                    return fromImage;
                }
            }

            if (!string.IsNullOrWhiteSpace(coverLocalPath))
            {
                var fromCover = CreateIconFromImage(request.AppId, coverLocalPath, log);
                if (!string.IsNullOrWhiteSpace(fromCover))
                {
                    return fromCover;
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Genera una caratula cuadrada PNG usando el icono asociado a un ejecutable.
        /// </summary>
        /// <param name="appId">Identificador del juego usado al guardar el fallback en cache.</param>
        /// <param name="executablePath">Ruta del ejecutable cuyo icono embebido se desea aprovechar.</param>
        /// <param name="log">Callback de diagnostico para informar la generacion del fallback.</param>
        /// <returns>Ruta local del PNG generado, o cadena vacia si el icono no pudo extraerse.</returns>
        public string CreateCoverFromExecutableIcon(string appId, string executablePath, Action<string> log)
        {
            try
            {
                using var icon = Icon.ExtractAssociatedIcon(executablePath);
                if (icon == null)
                {
                    return string.Empty;
                }

                var bitmapSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromWidthAndHeight(256, 256));

                var outputPath = _artworkCacheService.StoreCoverFromBytes(
                    appId,
                    EncodeBitmapAsPng(RenderSquareBitmap(bitmapSource)),
                    ".png");

                log($"Se generó una carátula fallback desde el icono del ejecutable: {Path.GetFileName(executablePath)}");
                return outputPath;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return string.Empty;
            }
        }

        private string CreateIconFromExecutable(string appId, string executablePath, Action<string> log)
        {
            try
            {
                if (!File.Exists(executablePath))
                {
                    return string.Empty;
                }

                log($"Icono de shortcut resuelto desde ejecutable: {Path.GetFileName(executablePath)}");
                return executablePath;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return string.Empty;
            }
        }

        private static bool IsUsableCachedIcon(string? cachedIconPath)
        {
            if (string.IsNullOrWhiteSpace(cachedIconPath) || !File.Exists(cachedIconPath))
            {
                return false;
            }

            try
            {
                var fileInfo = new FileInfo(cachedIconPath);
                return fileInfo.Length > 2048;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return false;
            }
        }

        private string CreateIconFromImage(string appId, string imagePath, Action<string> log)
        {
            try
            {
                var bitmap = LoadBitmap(imagePath);
                if (bitmap == null)
                {
                    return string.Empty;
                }

                var outputPath = _artworkCacheService.GetIconOutputPath(appId);
                SaveBitmapAsIco(RenderSquareBitmap(bitmap), outputPath);
                log($"Icono de shortcut generado desde imagen local: {Path.GetFileName(imagePath)}");
                return outputPath;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return string.Empty;
            }
        }

        private static BitmapSource? LoadBitmap(string path)
        {
            if (Path.GetExtension(path).Equals(".webp", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            using var stream = File.OpenRead(path);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            return decoder.Frames.Count > 0 ? decoder.Frames[0] : null;
        }

        private static RenderTargetBitmap RenderSquareBitmap(BitmapSource source)
        {
            const int side = 256;
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(System.Windows.Media.Brushes.Transparent, null, new Rect(0, 0, side, side));

                var scale = Math.Min((double)side / source.PixelWidth, (double)side / source.PixelHeight);
                var width = source.PixelWidth * scale;
                var height = source.PixelHeight * scale;
                var x = (side - width) / 2;
                var y = (side - height) / 2;
                context.DrawImage(source, new Rect(x, y, width, height));
            }

            var bitmap = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        private static byte[] EncodeBitmapAsPng(BitmapSource bitmap)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }

        private static void SaveBitmapAsIco(BitmapSource bitmap, string outputPath)
        {
            var pngBytes = EncodeBitmapAsPng(bitmap);
            using var stream = File.Create(outputPath);
            using var writer = new BinaryWriter(stream);
            // Escribe una cabecera ICO minima que apunta al PNG renderizado para que Windows lo trate como icono valido.
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(pngBytes.Length);
            writer.Write(22);
            writer.Write(pngBytes);
        }
    }
}
