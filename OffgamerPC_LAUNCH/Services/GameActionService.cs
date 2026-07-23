using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Encapsula acciones del sistema operativo disparadas desde la UI sobre juegos y Steam.
    /// </summary>
    public class GameActionService : IGameActionService
    {
        private static readonly string[] AllowedExternalHosts =
        [
            "offgamerpc.site",
            "www.offgamerpc.site"
        ];

        private readonly ILauncherLogService _logger;

        public GameActionService(ILauncherLogService logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Abre una carpeta de instalacion en el explorador.
        /// </summary>
        /// <param name="installPath">Ruta absoluta a abrir.</param>
        /// <returns><see langword="true"/> si la accion pudo lanzarse.</returns>
        public bool OpenInstallFolder(string installPath)
        {
            try
            {
                if (TryResolveExistingDirectory(installPath, out var normalizedPath))
                {
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{normalizedPath}\"", UseShellExecute = true });
                    return true;
                }

                _logger.Log("game-action", "Solicitud de apertura de carpeta rechazada por ruta invalida.");
                return false;
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al abrir carpeta de instalacion: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Abre la ficha del juego dentro de la biblioteca de Steam.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns><see langword="true"/> si la accion pudo lanzarse.</returns>
        public bool OpenInSteamLibrary(string appId)
        {
            if (!IsValidSteamAppId(appId))
            {
                _logger.Log("game-action", "Solicitud de biblioteca de Steam rechazada por AppId invalido.");
                return false;
            }

            try
            {
                return OpenSteamUri($"steam://nav/games/details/{appId}");
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al abrir biblioteca de Steam: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Abre la pantalla de login o selector de cuentas de Steam.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam para ubicar el ejecutable.</param>
        /// <returns><see langword="true"/> si la accion pudo lanzarse.</returns>
        public bool OpenSteamLogin(string steamPath)
        {
            try
            {
                if (OpenSteamUri("steam://open/login"))
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al abrir URI de login de Steam: {ex.Message}");
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(steamPath))
                {
                    var steamExePath = Path.Combine(steamPath, "steam.exe");
                    if (IsTrustedSteamExecutable(steamExePath))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = steamExePath,
                            WorkingDirectory = steamPath,
                            UseShellExecute = true
                        });
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al ejecutar steam.exe manualmente: {ex.Message}");
            }

            try
            {
                return OpenSteamUri("steam://open/main");
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al abrir URI principal de Steam: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Abre el flujo de desinstalacion de un juego dentro de Steam.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <returns><see langword="true"/> si la accion pudo lanzarse.</returns>
        public bool OpenSteamUninstall(string appId)
        {
            if (!IsValidSteamAppId(appId))
            {
                _logger.Log("game-action", "Solicitud de desinstalacion de Steam rechazada por AppId invalido.");
                return false;
            }

            try
            {
                return OpenSteamUri($"steam://uninstall/{appId}");
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al iniciar desinstalacion de juego: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Abre una URL externa en el navegador predeterminado del equipo.
        /// </summary>
        /// <param name="url">Direccion absoluta HTTP o HTTPS.</param>
        /// <returns><see langword="true"/> si la accion pudo lanzarse.</returns>
        public bool OpenExternalUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var parsedUri))
            {
                return false;
            }

            var scheme = parsedUri.Scheme;
            if (!string.Equals(scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!AllowedExternalHosts.Contains(parsedUri.Host, StringComparer.OrdinalIgnoreCase))
            {
                _logger.Log("game-action", $"URL externa rechazada por host no permitido: {parsedUri.Host}");
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = parsedUri.AbsoluteUri,
                    UseShellExecute = true
                });
                return true;
            }
            catch (Exception ex)
            {
                _logger.Log("game-action", $"Error al abrir URL externa: {ex.Message}");
                return false;
            }
        }

        private static bool OpenSteamUri(string uri)
        {
            Process.Start(new ProcessStartInfo { FileName = uri, UseShellExecute = true });
            return true;
        }

        private static bool IsValidSteamAppId(string appId)
        {
            var trimmed = appId?.Trim();
            return !string.IsNullOrWhiteSpace(trimmed) &&
                   trimmed.Length <= 12 &&
                   trimmed.All(char.IsDigit);
        }

        private static bool TryResolveExistingDirectory(string path, out string normalizedPath)
        {
            normalizedPath = string.Empty;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            try
            {
                var candidate = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
                if (!Path.IsPathFullyQualified(candidate) || !Directory.Exists(candidate))
                {
                    return false;
                }

                normalizedPath = candidate;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsTrustedSteamExecutable(string path)
        {
            try
            {
                var fullPath = Path.GetFullPath(path);
                if (!Path.GetFileName(fullPath).Equals("steam.exe", StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(fullPath))
                {
                    return false;
                }

                var versionInfo = FileVersionInfo.GetVersionInfo(fullPath);
                return string.IsNullOrWhiteSpace(versionInfo.CompanyName) ||
                       versionInfo.CompanyName.Contains("Valve", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}
