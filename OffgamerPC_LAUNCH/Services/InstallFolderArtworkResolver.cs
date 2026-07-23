using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Inspecciona la carpeta de instalacion de un juego para localizar imagenes promocionales y ejecutables probables.
    /// </summary>
    /// <remarks>
    /// La exploracion esta acotada en profundidad y cantidad de directorios para minimizar el costo de examinar
    /// instalaciones grandes, y usa heuristicas de nombre, tamano y ubicacion para puntuar candidatos.
    /// </remarks>
    public class InstallFolderArtworkResolver : IInstallFolderArtworkResolver
    {
        private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];
        private static readonly string[] ExecutableExtensions = [".exe"];

        /// <summary>
        /// Busca artwork y ejecutables dentro de la instalacion indicada y devuelve los mejores candidatos.
        /// </summary>
        /// <param name="installPath">Ruta raiz donde esta instalado el juego.</param>
        /// <param name="gameName">Nombre visible del juego, usado para ponderar coincidencias.</param>
        /// <param name="log">Callback opcional para registrar los candidatos finalmente seleccionados.</param>
        /// <returns>Resultado con la mejor imagen y hasta dos ejecutables priorizados.</returns>
        public InstallFolderArtworkResult Scan(string installPath, string gameName, Action<string> log)
        {
            var result = new InstallFolderArtworkResult
            {
                InstallPath = installPath
            };

            if (string.IsNullOrWhiteSpace(installPath) || !Directory.Exists(installPath))
            {
                return result;
            }

            var imageCandidates = new List<(string path, int score)>();
            var executableCandidates = new List<(string path, int score)>();
            foreach (var file in EnumerateCandidateFiles(installPath))
            {
                // Cada archivo encontrado se clasifica como imagen o ejecutable para aplicar heuristicas separadas.
                var extension = Path.GetExtension(file);
                if (ImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                {
                    imageCandidates.Add((file, ScoreImage(gameName, installPath, file)));
                }
                else if (ExecutableExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                {
                    executableCandidates.Add((file, ScoreExecutable(gameName, installPath, file)));
                }
            }

            result.BestImagePath = imageCandidates
                .OrderByDescending(candidate => candidate.score)
                .ThenBy(candidate => candidate.path.Length)
                .Select(candidate => candidate.path)
                .FirstOrDefault() ?? string.Empty;

            var orderedExecutables = executableCandidates
                .OrderByDescending(candidate => candidate.score)
                .ThenBy(candidate => candidate.path.Length)
                .Select(candidate => candidate.path)
                .Take(2)
                .ToList();

            result.PrimaryExecutablePath = orderedExecutables.ElementAtOrDefault(0) ?? string.Empty;
            result.SecondaryExecutablePath = orderedExecutables.ElementAtOrDefault(1) ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(result.BestImagePath))
            {
                log($"Artwork de instalación seleccionado: {Path.GetFileName(result.BestImagePath)}");
            }

            if (!string.IsNullOrWhiteSpace(result.PrimaryExecutablePath))
            {
                log($"Ejecutable principal resuelto: {Path.GetFileName(result.PrimaryExecutablePath)}");
            }

            return result;
        }

        private static IEnumerable<string> EnumerateCandidateFiles(string rootPath)
        {
            var pending = new Queue<(string path, int depth)>();
            pending.Enqueue((rootPath, 0));
            var visitedDirectories = 0;

            while (pending.Count > 0 && visitedDirectories < 90)
            {
                // Recorre la instalacion por niveles con limites duros para evitar exploraciones excesivas.
                var (currentPath, depth) = pending.Dequeue();
                visitedDirectories++;

                string[] files;
                try
                {
                    files = Directory.GetFiles(currentPath);
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                    continue;
                }

                foreach (var file in files)
                {
                    yield return file;
                }

                if (depth >= 2)
                {
                    continue;
                }

                string[] directories;
                try
                {
                    directories = Directory.GetDirectories(currentPath);
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                    continue;
                }

                foreach (var directory in directories.Take(20))
                {
                    pending.Enqueue((directory, depth + 1));
                }
            }
        }

        private static int ScoreImage(string gameName, string installRoot, string path)
        {
            var fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            var score = 0;
            score += ScoreByGameTokens(gameName, fileName) * 25;

            if (fileName.Contains("cover", StringComparison.Ordinal) ||
                fileName.Contains("poster", StringComparison.Ordinal) ||
                fileName.Contains("keyart", StringComparison.Ordinal) ||
                fileName.Contains("capsule", StringComparison.Ordinal) ||
                fileName.Contains("library", StringComparison.Ordinal))
            {
                score += 180;
            }

            if (fileName.Contains("splash", StringComparison.Ordinal) ||
                fileName.Contains("banner", StringComparison.Ordinal) ||
                fileName.Contains("header", StringComparison.Ordinal) ||
                fileName.Contains("hero", StringComparison.Ordinal) ||
                fileName.Contains("art", StringComparison.Ordinal) ||
                fileName.Contains("background", StringComparison.Ordinal))
            {
                score += 110;
            }

            if (fileName.Contains("logo", StringComparison.Ordinal))
            {
                score += 30;
            }

            if (fileName.Contains("icon", StringComparison.Ordinal) ||
                fileName.Contains("thumb", StringComparison.Ordinal) ||
                fileName.Contains("avatar", StringComparison.Ordinal))
            {
                score -= 40;
            }

            score += ScoreByDepth(installRoot, path, 60, 25, 5);
            score += ScoreByImageDimensions(path);
            return score;
        }

        private static int ScoreExecutable(string gameName, string installRoot, string path)
        {
            var fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            var score = 0;
            score += ScoreByGameTokens(gameName, fileName) * 40;
            score += ScoreByDepth(installRoot, path, 90, 35, 10);

            if (fileName.Contains("launcher", StringComparison.Ordinal))
            {
                score += 35;
            }

            if (fileName.Contains("game", StringComparison.Ordinal) ||
                fileName.Contains("shipping", StringComparison.Ordinal) ||
                fileName.Contains("win64", StringComparison.Ordinal) ||
                fileName.Contains("x64", StringComparison.Ordinal))
            {
                score += 25;
            }

            if (fileName.Contains("unins", StringComparison.Ordinal) ||
                fileName.Contains("uninstall", StringComparison.Ordinal) ||
                fileName.Contains("installer", StringComparison.Ordinal) ||
                fileName.Contains("install", StringComparison.Ordinal) ||
                fileName.Contains("setup", StringComparison.Ordinal) ||
                fileName.Contains("autorun", StringComparison.Ordinal) ||
                fileName.Contains("uplay", StringComparison.Ordinal) ||
                fileName.Contains("ubisoftconnect", StringComparison.Ordinal) ||
                fileName.Contains("crashpad", StringComparison.Ordinal) ||
                fileName.Contains("unitycrashhandler", StringComparison.Ordinal) ||
                fileName.Contains("easyanticheat", StringComparison.Ordinal) ||
                fileName.Contains("crash", StringComparison.Ordinal) ||
                fileName.Contains("report", StringComparison.Ordinal) ||
                fileName.Contains("eac", StringComparison.Ordinal) ||
                fileName.Contains("benchmark", StringComparison.Ordinal) ||
                fileName.Contains("redist", StringComparison.Ordinal) ||
                fileName.Contains("vc_", StringComparison.Ordinal) ||
                fileName.Contains("helper", StringComparison.Ordinal))
            {
                score -= 220;
            }

            try
            {
                var size = new FileInfo(path).Length;
                score += (int)Math.Min(size / (1024 * 1024), 80);
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
            }

            return score;
        }

        private static int ScoreByGameTokens(string gameName, string candidate)
        {
            var tokens = gameName
                .Split([' ', '-', '_', ':', '\'', '"', '.', ',', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
                .Where(token => token.Length >= 3)
                .Select(token => token.ToLowerInvariant())
                .Distinct()
                .ToList();

            return tokens.Count(token => candidate.Contains(token, StringComparison.Ordinal));
        }

        private static int ScoreByDepth(string root, string path, int rootScore, int childScore, int deepScore)
        {
            var relativePath = Path.GetRelativePath(root, path);
            var depth = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length - 1;
            return depth switch
            {
                <= 0 => rootScore,
                1 => childScore,
                _ => deepScore
            };
        }

        private static int ScoreByImageDimensions(string path)
        {
            try
            {
                if (Path.GetExtension(path).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                {
                    return 10;
                }

                using var stream = File.OpenRead(path);
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var frame = decoder.Frames.FirstOrDefault();
                if (frame == null || frame.PixelWidth <= 0 || frame.PixelHeight <= 0)
                {
                    return 0;
                }

                var areaScore = Math.Min((frame.PixelWidth * frame.PixelHeight) / 25000, 120);
                var ratio = (double)frame.PixelWidth / frame.PixelHeight;
                var ratioScore = Math.Abs(ratio - 0.67) < 0.25
                    ? 90
                    : Math.Abs(ratio - 1.75) < 0.4
                        ? 70
                        : Math.Abs(ratio - 1.0) < 0.2
                            ? 40
                            : 10;

                return areaScore + ratioScore;
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
                return 0;
            }
        }
    }
}
