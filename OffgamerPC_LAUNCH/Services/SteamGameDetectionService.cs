using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Recorre las bibliotecas locales de Steam, parsea sus manifiestos y construye el catalogo mostrado por el launcher.
    /// </summary>
    public class SteamGameDetectionService : ISteamGameDetectionService
    {
        private readonly IGameAccountResolverService _resolver;
        private readonly IGameArtworkService _gameArtworkService;

        /// <summary>
        /// Inicializa el servicio con los componentes que resuelven artwork y asociaciones de cuenta.
        /// </summary>
        /// <param name="resolver">Servicio heuristico que intenta mapear juegos a cuentas.</param>
        /// <param name="gameArtworkService">Servicio que resuelve caratulas e iconos.</param>
        public SteamGameDetectionService(IGameAccountResolverService resolver, IGameArtworkService gameArtworkService)
        {
            _resolver = resolver;
            _gameArtworkService = gameArtworkService;
        }

        /// <summary>
        /// Escanea todas las bibliotecas registradas en Steam y devuelve los juegos instalados con su metadata visible.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <returns>Resultado del escaneo con juegos y log detallado.</returns>
        public GameDetectionResult GetInstalledGames(string steamPath)
        {
            var result = new GameDetectionResult();
            Action<string> log = message => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            log("=== INICIANDO ESCANEO DE JUEGOS ===");

            if (string.IsNullOrEmpty(steamPath) || !Directory.Exists(steamPath))
            {
                log($"ERROR: La ruta de Steam proporcionada no existe o esta vacia: '{steamPath}'");
                result.Success = false;
                return result;
            }

            log($"Ruta principal de Steam: {steamPath}");
            _resolver.RefreshCache(steamPath);

            var libraryFoldersPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
            var libraryPaths = new List<string> { steamPath };

            if (File.Exists(libraryFoldersPath))
            {
                log($"Leyendo libraryfolders.vdf en: {libraryFoldersPath}");
                try
                {
                    var vdfText = File.ReadAllText(libraryFoldersPath);
                    var vdf = VdfConvert.Deserialize(vdfText);

                    // libraryfolders.vdf enumera bibliotecas adicionales; la principal ya esta incluida desde steamPath.
                    var libsFound = 0;
                    foreach (var child in vdf.Value.Children())
                    {
                        if (child is not VProperty prop || prop.Value is not VObject obj)
                        {
                            continue;
                        }

                        var pathVal = GetVdfValue(obj, "path");
                        if (string.IsNullOrEmpty(pathVal))
                        {
                            continue;
                        }

                        pathVal = pathVal.Replace("\\\\", "\\");
                        if (libraryPaths.Contains(pathVal, StringComparer.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        libraryPaths.Add(pathVal);
                        libsFound++;
                    }

                    log($"Encontradas {libsFound} bibliotecas adicionales en libraryfolders.vdf.");
                }
                catch (Exception ex)
                {
                    log($"ERROR al parsear libraryfolders.vdf: {ex.Message}");
                }
            }
            else
            {
                log("ADVERTENCIA: No se encontro libraryfolders.vdf. Solo se buscara en la ruta principal.");
            }

            log($"Total bibliotecas a procesar: {libraryPaths.Count}");

            foreach (var libraryPath in libraryPaths)
            {
                log($"Procesando biblioteca: {libraryPath}");
                var steamAppsPath = Path.Combine(libraryPath, "steamapps");
                if (!Directory.Exists(steamAppsPath))
                {
                    log($"-> Omitiendo, carpeta steamapps inexistente en {libraryPath}");
                    continue;
                }

                string[] manifestFiles;
                try
                {
                    manifestFiles = Directory.GetFiles(steamAppsPath, "appmanifest_*.acf");
                }
                catch (Exception ex)
                {
                    log($"-> ERROR leyendo manifests en {steamAppsPath}: {ex.Message}");
                    continue;
                }

                log($"-> Encontrados {manifestFiles.Length} archivos appmanifest en esta biblioteca.");

                var parsedSuccess = 0;
                foreach (var manifestFile in manifestFiles)
                {
                    try
                    {
                        var manifestText = File.ReadAllText(manifestFile);
                        var manifestVdf = VdfConvert.Deserialize(manifestText);
                        if (manifestVdf.Value is not VObject appState)
                        {
                            log($"-> ERROR: Manifest invalido (no es VObject): {Path.GetFileName(manifestFile)}");
                            continue;
                        }

                        var appId = GetVdfValue(appState, "appid", "AppID");
                        var name = GetVdfValue(appState, "name", "Name");
                        var installDir = GetVdfValue(appState, "installdir", "InstallDir");
                        var installPath = BuildInstallPath(libraryPath, installDir);

                        var sizeOnDisk = 0L;
                        var sizeStr = GetVdfValue(appState, "SizeOnDisk", "sizeondisk");
                        if (long.TryParse(sizeStr, out var size))
                        {
                            sizeOnDisk = size;
                        }

                        if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(name))
                        {
                            log($"-> ADVERTENCIA: Manifest sin appId o nombre identificable: {Path.GetFileName(manifestFile)}");
                            continue;
                        }

                        if (string.IsNullOrEmpty(name))
                        {
                            name = "Unknown Game";
                        }

                        // Se filtran redistribuibles y runtimes de Steam para no llenar la UI con entradas tecnicas
                        // que no representan juegos lanzables para el usuario.
                        if (appId == "228980" || appId == "250820" ||
                            name.Contains("Steamworks Common Redistributables", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Proton ", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Multiplayer", StringComparison.OrdinalIgnoreCase))
                        {
                            log($"-> Ignorando entrada no deseada de Steam: {name}");
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installPath))
                        {
                            log($"-> Omitiendo manifest huérfano sin carpeta instalada: {name} ({appId}) en {installPath}");
                            continue;
                        }

                        // Primero se resuelven assets visibles y luego la asociacion de cuenta para dejar la tarjeta
                        // del juego completa antes de enviarla al frontend.
                        var artwork = _gameArtworkService.Resolve(
                            new GameArtworkRequest
                            {
                                SteamPath = steamPath,
                                AppId = appId,
                                GameName = name,
                                LibraryPath = libraryPath,
                                InstallDir = installDir
                            },
                            log);

                        var (steamId, confidence) = _resolver.ResolveAccount(appId, manifestText, steamPath);
                        if (!string.IsNullOrEmpty(steamId))
                        {
                            log($"-> Cuenta asociada resuelta para {name}: {steamId} ({confidence})");
                        }

                        result.Games.Add(new GameModel
                        {
                            AppId = appId,
                            Name = name,
                            InstallDir = installDir,
                            SizeOnDisk = sizeOnDisk,
                            LibraryPath = libraryPath,
                            IconPath = artwork.IconPath,
                            CoverPath = artwork.CoverPath,
                            CoverFitMode = artwork.CoverFitMode,
                            AssociatedSteamId = steamId,
                            AssociationConfidence = confidence
                        });
                        parsedSuccess++;
                    }
                    catch (Exception ex)
                    {
                        log($"-> ERROR procesando {Path.GetFileName(manifestFile)}: {ex.Message}");
                    }
                }

                log($"-> Juegos parseados exitosamente: {parsedSuccess}/{manifestFiles.Length}");
            }

            result.Games.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
            log($"=== ESCANEO FINALIZADO - Total Juegos Encontrados: {result.Games.Count} ===");
            return result;
        }

        private static string BuildInstallPath(string libraryPath, string installDir)
        {
            if (string.IsNullOrWhiteSpace(libraryPath) || string.IsNullOrWhiteSpace(installDir))
            {
                return string.Empty;
            }

            return Path.Combine(libraryPath, "steamapps", "common", installDir);
        }

        private static string GetVdfValue(VObject obj, params string[] possibleKeys)
        {
            foreach (var key in possibleKeys)
            {
                var prop = obj.Children().OfType<VProperty>().FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));
                if (prop != null && prop.Value is VValue value && value.Value != null)
                {
                    return value.ToString() ?? string.Empty;
                }
            }

            return string.Empty;
        }
    }
}
