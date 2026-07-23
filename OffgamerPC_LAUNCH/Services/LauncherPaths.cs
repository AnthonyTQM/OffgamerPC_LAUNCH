using System;
using System.IO;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Centraliza todas las rutas persistentes usadas por el launcher para estado, cache, logs y respaldos.
    /// </summary>
    public static class LauncherPaths
    {
        static LauncherPaths()
        {
            EnsureDirectories();
            MigrateLegacySteamVdfBackups();
        }

        /// <summary>
        /// Obtiene la raiz persistente del launcher.
        /// </summary>
        public static string RootPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OffgamerPC_LAUNCH");

        /// <summary>
        /// Carpeta de logs activos.
        /// </summary>
        public static string LogsRoot => Path.Combine(RootPath, "logs");
        /// <summary>
        /// Carpeta de logs archivados.
        /// </summary>
        public static string ArchivedLogsRoot => Path.Combine(LogsRoot, "archive");
        /// <summary>
        /// Carpeta raiz de caches.
        /// </summary>
        public static string CacheRoot => Path.Combine(RootPath, "cache");
        /// <summary>
        /// Carpeta del perfil WebView2.
        /// </summary>
        public static string WebViewCacheRoot => Path.Combine(CacheRoot, "webview2");
        /// <summary>
        /// Carpeta del cache de artwork.
        /// </summary>
        public static string ArtworkCacheRoot => Path.Combine(CacheRoot, "artwork");
        /// <summary>
        /// Carpeta raiz de estado persistido.
        /// </summary>
        public static string StateRoot => Path.Combine(RootPath, "state");
        /// <summary>
        /// Archivo de configuracion general del launcher.
        /// </summary>
        public static string SettingsFilePath => Path.Combine(StateRoot, "launcher-settings.json");
        /// <summary>
        /// Carpeta del modulo Ubisoft Offline.
        /// </summary>
        public static string UbisoftOfflineRoot => Path.Combine(StateRoot, "ubisoft-offline");
        /// <summary>
        /// Archivo de configuracion de Ubisoft Offline.
        /// </summary>
        public static string UbisoftOfflineConfigFilePath => Path.Combine(UbisoftOfflineRoot, "ac_tkr_config.json");
        /// <summary>
        /// Archivo de sesion de Ubisoft Offline.
        /// </summary>
        public static string UbisoftOfflineSessionFilePath => Path.Combine(UbisoftOfflineRoot, "ac_tkr_state.json");
        /// <summary>
        /// Carpeta raiz de modulos de soluciones.
        /// </summary>
        public static string SolutionsRoot => Path.Combine(StateRoot, "solutions");
        /// <summary>
        /// Carpeta del modulo AC1.
        /// </summary>
        public static string Ac1PatchRoot => Path.Combine(SolutionsRoot, "ac1-patch");
        /// <summary>
        /// Archivo de configuracion del modulo AC1.
        /// </summary>
        public static string Ac1PatchConfigFilePath => Path.Combine(Ac1PatchRoot, "config.json");
        /// <summary>
        /// Archivo de estado del modulo AC1.
        /// </summary>
        public static string Ac1PatchStateFilePath => Path.Combine(Ac1PatchRoot, "state.json");
        /// <summary>
        /// Carpeta del modulo RD2.
        /// </summary>
        public static string Rd2SolutionRoot => Path.Combine(SolutionsRoot, "rd2-solution");
        /// <summary>
        /// Archivo de configuracion del modulo RD2.
        /// </summary>
        public static string Rd2SolutionConfigFilePath => Path.Combine(Rd2SolutionRoot, "config.json");
        /// <summary>
        /// Archivo de estado del modulo RD2.
        /// </summary>
        public static string Rd2SolutionStateFilePath => Path.Combine(Rd2SolutionRoot, "state.json");
        /// <summary>
        /// Carpeta del modulo de fixes descargables.
        /// </summary>
        public static string DownloadableFixesRoot => Path.Combine(SolutionsRoot, "downloadable-fixes");
        /// <summary>
        /// Archivo de configuracion del catalogo de fixes descargables.
        /// </summary>
        public static string DownloadableFixesConfigFilePath => Path.Combine(DownloadableFixesRoot, "config.json");
        /// <summary>
        /// Archivo de estado del catalogo de fixes descargables.
        /// </summary>
        public static string DownloadableFixesStateFilePath => Path.Combine(DownloadableFixesRoot, "state.json");
        /// <summary>
        /// Archivo de cache local del ultimo catalogo sincronizado.
        /// </summary>
        public static string DownloadableFixesCatalogCacheFilePath => Path.Combine(DownloadableFixesRoot, "catalog-cache.json");
        /// <summary>
        /// Carpeta raiz donde se guardan paquetes descargados y extraidos.
        /// </summary>
        public static string DownloadableFixesPackagesRoot => Path.Combine(CacheRoot, "downloadable-fixes");
        /// <summary>
        /// Carpeta de respaldos del modulo de fixes descargables.
        /// </summary>
        public static string DownloadableFixesBackupsRoot => Path.Combine(BackupsRoot, "downloadable-fixes");
        /// <summary>
        /// Carpeta centralizada de respaldos de VDF de Steam.
        /// </summary>
        public static string SteamVdfBackupsRoot => Path.Combine(BackupsRoot, "steam-vdf");
        /// <summary>
        /// Carpeta privada donde se descargan instaladores de actualizacion.
        /// </summary>
        public static string UpdatesRoot => Path.Combine(CacheRoot, "updates");
        /// <summary>
        /// Carpeta raiz de respaldos.
        /// </summary>
        public static string BackupsRoot => Path.Combine(RootPath, "backups");
        /// <summary>
        /// Carpeta del ultimo respaldo de RD2.
        /// </summary>
        public static string Rd2SolutionBackupRoot => Path.Combine(BackupsRoot, "rd2-solution-latest");
        /// <summary>
        /// Carpeta de respaldos de userdata.
        /// </summary>
        public static string UserDataBackupsRoot => Path.Combine(BackupsRoot, "userdata");
        /// <summary>
        /// Carpeta de reparaciones profundas.
        /// </summary>
        public static string RepairRoot => Path.Combine(RootPath, "repair");
        /// <summary>
        /// Carpeta de diagnosticos.
        /// </summary>
        public static string DiagnosticsRoot => Path.Combine(RootPath, "diagnostics");
        /// <summary>
        /// Carpeta de crash logs.
        /// </summary>
        public static string CrashRoot => Path.Combine(DiagnosticsRoot, "crashes");
        /// <summary>
        /// Flag usado para pedir un reseteo diferido del perfil WebView.
        /// </summary>
        public static string WebViewResetFlagPath => Path.Combine(DiagnosticsRoot, "reset-webview-cache.flag");

        /// <summary>
        /// Garantiza que todas las carpetas persistentes requeridas existan.
        /// </summary>
        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(RootPath);
            Directory.CreateDirectory(LogsRoot);
            Directory.CreateDirectory(ArchivedLogsRoot);
            Directory.CreateDirectory(CacheRoot);
            Directory.CreateDirectory(WebViewCacheRoot);
            Directory.CreateDirectory(ArtworkCacheRoot);
            Directory.CreateDirectory(StateRoot);
            Directory.CreateDirectory(UbisoftOfflineRoot);
            Directory.CreateDirectory(SolutionsRoot);
            Directory.CreateDirectory(Ac1PatchRoot);
            Directory.CreateDirectory(DownloadableFixesRoot);
            Directory.CreateDirectory(BackupsRoot);
            Directory.CreateDirectory(Rd2SolutionRoot);
            Directory.CreateDirectory(Rd2SolutionBackupRoot);
            Directory.CreateDirectory(DownloadableFixesPackagesRoot);
            Directory.CreateDirectory(DownloadableFixesBackupsRoot);
            Directory.CreateDirectory(UserDataBackupsRoot);
            Directory.CreateDirectory(RepairRoot);
            Directory.CreateDirectory(DiagnosticsRoot);
            Directory.CreateDirectory(CrashRoot);
            Directory.CreateDirectory(SteamVdfBackupsRoot);
            Directory.CreateDirectory(UpdatesRoot);
        }

        /// <summary>
        /// Copia respaldos creados por versiones antiguas a la carpeta privada del usuario.
        /// Los originales se conservan para que una migracion nunca destruya datos.
        /// </summary>
        private static void MigrateLegacySteamVdfBackups()
        {
            var legacyRoots = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "backups", "steam-vdf")
            };

            foreach (var legacyRoot in legacyRoots)
            {
                try
                {
                    if (!Directory.Exists(legacyRoot) ||
                        string.Equals(
                            Path.GetFullPath(legacyRoot).TrimEnd(Path.DirectorySeparatorChar),
                            Path.GetFullPath(SteamVdfBackupsRoot).TrimEnd(Path.DirectorySeparatorChar),
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    foreach (var sourceFile in Directory.EnumerateFiles(legacyRoot, "*.vdf", SearchOption.TopDirectoryOnly))
                    {
                        var destinationFile = Path.Combine(SteamVdfBackupsRoot, Path.GetFileName(sourceFile));
                        if (!File.Exists(destinationFile))
                        {
                            File.Copy(sourceFile, destinationFile, overwrite: false);
                        }
                    }
                }
                catch
                {
                    // Una migracion fallida no debe impedir que el launcher arranque.
                }
            }
        }
    }
}
