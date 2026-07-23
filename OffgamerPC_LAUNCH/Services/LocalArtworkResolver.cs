using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Localiza caratulas ya presentes en el ecosistema local de Steam para un juego concreto.
    /// </summary>
    /// <remarks>
    /// La busqueda combina los caches de biblioteca de Steam con carpetas grid personalizadas por usuario para
    /// reaprovechar artwork existente antes de recurrir a otras fuentes mas costosas.
    /// </remarks>
    public class LocalArtworkResolver : ILocalArtworkResolver
    {
        private const double TargetCardRatio = 2.28;

        private static readonly string[] FlatPatterns =
        {
            "{0}_library_header.jpg",
            "{0}_library_header.png",
            "{0}_header.jpg",
            "{0}_header.png",
            "{0}_library_hero.jpg",
            "{0}_library_hero.png",
            "{0}_capsule_616x353.jpg",
            "{0}_capsule_616x353.png",
            "{0}_library_600x900_2x.jpg",
            "{0}_library_600x900.jpg",
            "{0}_library_600x900_2x.png",
            "{0}_library_600x900.png"
        };

        /// <summary>
        /// Busca la mejor caratula local disponible para el juego solicitado.
        /// </summary>
        /// <param name="request">Contexto del juego, incluyendo AppId y ruta base de Steam.</param>
        /// <param name="log">Callback opcional para registrar el archivo finalmente elegido.</param>
        /// <returns>Ruta de la imagen mejor puntuada, o cadena vacia si no existe ninguna candidata.</returns>
        public string ResolveCover(GameArtworkRequest request, Action<string> log)
        {
            var candidates = new List<string>();
            var libraryCacheDir = Path.Combine(request.SteamPath, "appcache", "librarycache");

            // Primero se prueban los nombres canonicos que Steam genera en librarycache para evitar recorridos innecesarios.
            candidates.AddRange(FindFlatCacheCandidates(libraryCacheDir, request.AppId));
            candidates.AddRange(FindNestedCacheCandidates(libraryCacheDir, request.AppId));
            // Luego se agregan las imagenes grid personalizadas por cuenta dentro de userdata.
            candidates.AddRange(FindInSteamGrid(request.SteamPath, request.AppId));

            var bestCandidate = candidates
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(path => ScoreCandidate(path))
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(bestCandidate))
            {
                log($"Artwork local seleccionado: {Path.GetFileName(bestCandidate)}");
            }

            return bestCandidate ?? string.Empty;
        }

        private static IEnumerable<string> FindFlatCacheCandidates(string libraryCacheDir, string appId)
        {
            if (!Directory.Exists(libraryCacheDir) || string.IsNullOrWhiteSpace(appId))
            {
                return Enumerable.Empty<string>();
            }

            var candidates = new List<string>();
            foreach (var pattern in FlatPatterns)
            {
                var path = Path.Combine(libraryCacheDir, string.Format(pattern, appId));
                if (File.Exists(path))
                {
                    candidates.Add(path);
                }
            }

            return candidates;
        }

        private static IEnumerable<string> FindNestedCacheCandidates(string libraryCacheDir, string appId)
        {
            var appDirectory = Path.Combine(libraryCacheDir, appId);
            if (!Directory.Exists(appDirectory))
            {
                return Enumerable.Empty<string>();
            }

            try
            {
                return Directory
                    .GetFiles(appDirectory, "*.*", SearchOption.AllDirectories)
                    .Where(IsSupportedImage)
                    .Take(200)
                    .ToList();
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return Enumerable.Empty<string>();
            }
        }

        private static IEnumerable<string> FindInSteamGrid(string steamPath, string appId)
        {
            if (string.IsNullOrWhiteSpace(steamPath) || string.IsNullOrWhiteSpace(appId))
            {
                return Enumerable.Empty<string>();
            }

            var userdataPath = Path.Combine(steamPath, "userdata");
            if (!Directory.Exists(userdataPath))
            {
                return Enumerable.Empty<string>();
            }

            var candidates = new List<string>();
            foreach (var userDir in Directory.GetDirectories(userdataPath))
            {
                var gridPath = Path.Combine(userDir, "config", "grid");
                if (!Directory.Exists(gridPath))
                {
                    continue;
                }

                try
                {
                    candidates.AddRange(
                        Directory.GetFiles(gridPath, $"{appId}*.*", SearchOption.TopDirectoryOnly)
                            .Where(IsSupportedImage));
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
            }

            return candidates;
        }

        private static int ScoreCandidate(string path)
        {
            var score = 0;
            var fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();

            if (fileName.Contains("library_header", StringComparison.Ordinal))
            {
                score += 260;
            }

            if (fileName.Contains("header", StringComparison.Ordinal))
            {
                score += 210;
            }

            if (fileName.Contains("library_hero", StringComparison.Ordinal) ||
                fileName.Contains("hero", StringComparison.Ordinal))
            {
                score += 200;
            }

            if (fileName.Contains("capsule", StringComparison.Ordinal))
            {
                score += 190;
            }

            if (fileName.Contains("600x900", StringComparison.Ordinal))
            {
                score += 60;
            }

            if (fileName.Contains("logo", StringComparison.Ordinal) ||
                fileName.Contains("icon", StringComparison.Ordinal))
            {
                score -= 220;
            }

            score += ScoreByImageDimensions(path);
            return score;
        }

        private static int ScoreByImageDimensions(string path)
        {
            try
            {
                if (Path.GetExtension(path).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                {
                    return 15;
                }

                using var stream = File.OpenRead(path);
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var frame = decoder.Frames.FirstOrDefault();
                if (frame == null || frame.PixelWidth <= 0 || frame.PixelHeight <= 0)
                {
                    return 0;
                }

                var ratio = (double)frame.PixelWidth / frame.PixelHeight;
                var ratioScore = 220 - (int)(Math.Abs(ratio - TargetCardRatio) * 100);
                var areaScore = Math.Min((frame.PixelWidth * frame.PixelHeight) / 30000, 140);

                if (ratio < 1.2)
                {
                    ratioScore -= 90;
                }

                return Math.Max(ratioScore, 0) + areaScore;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return 0;
            }
        }

        private static bool IsSupportedImage(string path)
        {
            var extension = Path.GetExtension(path);
            return extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".webp", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
        }
    }
}
