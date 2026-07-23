using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Orquesta la resolucion de caratulas e iconos para un juego combinando cache, recursos locales y fuentes remotas.
    /// </summary>
    /// <remarks>
    /// La seleccion prioriza primero los recursos ya disponibles en disco para evitar descargas innecesarias y solo usa
    /// fuentes online cuando la calidad de las opciones locales no alcanza un umbral aceptable para la UI.
    /// </remarks>
    public class GameArtworkService : IGameArtworkService
    {
        private const double TargetCardRatio = 2.14;
        private const int GoodCoverThreshold = 180;
        private readonly IArtworkCacheService _artworkCacheService;
        private readonly ILocalArtworkResolver _localArtworkResolver;
        private readonly IOnlineArtworkResolver _onlineArtworkResolver;
        private readonly IInstallFolderArtworkResolver _installFolderArtworkResolver;
        private readonly IGameIconResolverService _gameIconResolverService;

        /// <summary>
        /// Inicializa el servicio que consolida artwork desde multiples origenes.
        /// </summary>
        /// <param name="artworkCacheService">Servicio responsable de almacenar y recuperar archivos cacheados.</param>
        /// <param name="localArtworkResolver">Resolvedor de artwork local generado por Steam u otras fuentes ya presentes.</param>
        /// <param name="onlineArtworkResolver">Resolvedor que descarga caratulas desde fuentes remotas cuando hace falta.</param>
        /// <param name="installFolderArtworkResolver">Resolvedor que inspecciona la carpeta de instalacion del juego.</param>
        /// <param name="gameIconResolverService">Servicio encargado de derivar iconos y caratulas fallback desde ejecutables o imagenes.</param>
        public GameArtworkService(
            IArtworkCacheService artworkCacheService,
            ILocalArtworkResolver localArtworkResolver,
            IOnlineArtworkResolver onlineArtworkResolver,
            IInstallFolderArtworkResolver installFolderArtworkResolver,
            IGameIconResolverService gameIconResolverService)
        {
            _artworkCacheService = artworkCacheService;
            _localArtworkResolver = localArtworkResolver;
            _onlineArtworkResolver = onlineArtworkResolver;
            _installFolderArtworkResolver = installFolderArtworkResolver;
            _gameIconResolverService = gameIconResolverService;
        }

        /// <summary>
        /// Resuelve la caratula e icono mas apropiados para un juego segun el material disponible.
        /// </summary>
        /// <param name="request">Contexto del juego cuyos recursos visuales se van a localizar.</param>
        /// <param name="log">Callback opcional para registrar el origen y las decisiones tomadas durante la resolucion.</param>
        /// <returns>
        /// Un resultado con las rutas finales de caratula e icono que la interfaz puede consumir.
        /// </returns>
        public ResolvedGameArtwork Resolve(GameArtworkRequest request, Action<string> log)
        {
            var result = new ResolvedGameArtwork();
            // Escanea la carpeta de instalacion una sola vez para reutilizar tanto imagenes como ejecutables detectados.
            var installAssets = _installFolderArtworkResolver.Scan(request.InstallPath, request.GameName, log);

            var cachedCover = _artworkCacheService.TryGetCachedCoverPath(request.AppId);
            var localCover = _localArtworkResolver.ResolveCover(request, log);
            // La primera pasada prioriza recursos ya presentes en disco para responder rapido y sin depender de red.
            var selectedCover = SelectBestCover(
                [
                    ("cache", cachedCover ?? string.Empty),
                    ("steam-local", localCover ?? string.Empty),
                    ("install-folder", installAssets.BestImagePath ?? string.Empty)
                ],
                log);

            if (string.IsNullOrWhiteSpace(selectedCover.path) || selectedCover.score < GoodCoverThreshold)
            {
                // Solo se consulta la fuente online cuando no hay una caratula util o la calidad esperada para la tarjeta es baja.
                var onlineCover = _onlineArtworkResolver.DownloadCover(request.AppId, log);
                selectedCover = SelectBestCover(
                    [
                        (selectedCover.source, selectedCover.path),
                        ("steam-cdn", onlineCover)
                    ],
                    log);
            }

            if (!string.IsNullOrWhiteSpace(selectedCover.path))
            {
                ApplySelectedCover(result, request.AppId, selectedCover.path, log);
            }

            if (string.IsNullOrWhiteSpace(result.CoverLocalPath) && !string.IsNullOrWhiteSpace(installAssets?.BestImagePath))
            {
                result.CoverLocalPath = _artworkCacheService.StoreCoverFromFile(request.AppId, installAssets.BestImagePath);
                result.CoverPath = _artworkCacheService.GetCoverWebPath(result.CoverLocalPath);
                result.CoverFitMode = ResolveFitMode(result.CoverLocalPath);
            }

            if (string.IsNullOrWhiteSpace(result.CoverLocalPath) && !string.IsNullOrWhiteSpace(installAssets?.PrimaryExecutablePath))
            {
                // Como ultimo recurso se fabrica una caratula cuadrada desde el icono embebido en el ejecutable principal.
                var coverFromIcon = _gameIconResolverService.CreateCoverFromExecutableIcon(request.AppId, installAssets.PrimaryExecutablePath, log);
                if (!string.IsNullOrWhiteSpace(coverFromIcon))
                {
                    result.CoverLocalPath = coverFromIcon;
                    result.CoverPath = _artworkCacheService.GetCoverWebPath(coverFromIcon);
                    result.CoverFitMode = "contain";
                }
            }

            result.IconPath = _gameIconResolverService.ResolveIcon(
                request,
                installAssets ?? new InstallFolderArtworkResult(),
                result.CoverLocalPath,
                log);

            return result;
        }

        private void ApplySelectedCover(ResolvedGameArtwork result, string appId, string selectedCoverPath, Action<string> log)
        {
            var finalLocalPath = IsCachedCover(selectedCoverPath)
                ? selectedCoverPath
                : _artworkCacheService.StoreCoverFromFile(appId, selectedCoverPath);

            result.CoverLocalPath = finalLocalPath;
            result.CoverPath = _artworkCacheService.GetCoverWebPath(finalLocalPath);
            result.CoverFitMode = ResolveFitMode(finalLocalPath);

            if (!string.Equals(finalLocalPath, selectedCoverPath, StringComparison.OrdinalIgnoreCase))
            {
                log($"Carátula consolidada en caché: {Path.GetFileName(finalLocalPath)}");
            }
        }

        private (string source, string path, int score) SelectBestCover(IEnumerable<(string source, string path)> candidates, Action<string> log)
        {
            var best = candidates
                .Where(candidate => IsSupportedCoverCandidate(candidate.path))
                .Select(candidate => (candidate.source, candidate.path, score: ScoreCoverCandidate(candidate.path)))
                .OrderByDescending(candidate => candidate.score)
                .ThenBy(candidate => candidate.path.Length)
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(best.path))
            {
                log($"Carátula seleccionada desde {best.source}: {Path.GetFileName(best.path)} (score {best.score})");
            }

            return best;
        }

        private bool IsCachedCover(string path)
        {
            return !string.IsNullOrWhiteSpace(path) &&
                   path.StartsWith(_artworkCacheService.CoverCacheDirectory, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSupportedCoverCandidate(string? path)
        {
            return !string.IsNullOrWhiteSpace(path) && File.Exists(path);
        }

        private static int ScoreCoverCandidate(string path)
        {
            var fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            var score = 0;

            if (fileName.Contains("library_header", StringComparison.Ordinal))
            {
                score += 120;
            }

            if (fileName.Contains("header", StringComparison.Ordinal))
            {
                score += 90;
            }

            if (fileName.Contains("capsule", StringComparison.Ordinal))
            {
                score += 80;
            }

            if (fileName.Contains("hero", StringComparison.Ordinal))
            {
                score += 60;
            }

            if (fileName.Contains("600x900", StringComparison.Ordinal) ||
                fileName.Contains("portrait", StringComparison.Ordinal) ||
                fileName.Contains("poster", StringComparison.Ordinal))
            {
                score -= 120;
            }

            if (fileName.Contains("blur", StringComparison.Ordinal) ||
                fileName.Contains("logo", StringComparison.Ordinal) ||
                fileName.Contains("icon", StringComparison.Ordinal) ||
                fileName.Contains("thumb", StringComparison.Ordinal) ||
                fileName.Contains("avatar", StringComparison.Ordinal))
            {
                score -= 240;
            }

            score += ScoreCoverDimensions(path);
            return score;
        }

        private static int ScoreCoverDimensions(string path)
        {
            try
            {
                if (Path.GetExtension(path).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                {
                    return 80;
                }

                using var stream = File.OpenRead(path);
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var frame = decoder.Frames.FirstOrDefault();
                if (frame == null || frame.PixelWidth <= 0 || frame.PixelHeight <= 0)
                {
                    return 0;
                }

                var ratio = (double)frame.PixelWidth / frame.PixelHeight;
                var ratioScore = ratio switch
                {
                    >= 1.65 and <= 2.5 => 240 - (int)(Math.Abs(ratio - TargetCardRatio) * 110),
                    >= 1.3 and < 1.65 => 120 - (int)((1.65 - ratio) * 100),
                    >= 1.0 and < 1.3 => 40,
                    _ => -40
                };

                var areaScore = Math.Min((frame.PixelWidth * frame.PixelHeight) / 25000, 130);
                return Math.Max(ratioScore, -40) + areaScore;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return 0;
            }
        }

        private static string ResolveFitMode(string imagePath)
        {
            try
            {
                if (Path.GetExtension(imagePath).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                {
                    return "cover";
                }

                using var stream = File.OpenRead(imagePath);
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var frame = decoder.Frames.FirstOrDefault();
                if (frame == null || frame.PixelWidth <= 0 || frame.PixelHeight <= 0)
                {
                    return "cover";
                }

                var ratio = (double)frame.PixelWidth / frame.PixelHeight;
                return ratio >= 1.45 ? "cover" : "contain";
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return "cover";
            }
        }
    }
}
